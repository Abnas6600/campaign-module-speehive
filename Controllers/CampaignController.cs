using Microsoft.AspNetCore.Mvc;
using CampaignService.Data;
using CampaignService.Models;
using CampaignService.Services;
using CampaignService.DTOs;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.RateLimiting;

namespace CampaignService.Controllers;

[ApiController]
[Route("api/[controller]")]
public class CampaignController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly GeminiService _geminiService;
    private readonly ImageGenerationService _imageService;
    private readonly ILogger<CampaignController> _logger;

    public CampaignController(
        AppDbContext context,
        GeminiService geminiService,
        ImageGenerationService imageService,
        ILogger<CampaignController> logger)
    {
        _context = context;
        _geminiService = geminiService;
        _imageService = imageService;
        _logger = logger;
    }

    [HttpGet("events")]
    [EnableRateLimiting("ReadOnly")]
    public IActionResult GetEvents(int skip = 0, int take = 50)
    {
        if (skip < 0) skip = 0;
        if (take < 1) take = 1;
        if (take > 100) take = 100;
        var events = _context.Events.AsNoTracking().OrderBy(e => e.Id).Skip(skip).Take(take).ToList();
        var dtos = events.Select(e => new EventDto(
            e.Id,
            e.Title,
            e.Description,
            e.StartTime,
            e.EndTime,
            e.Location,
            e.EventType,
            e.GoogleEventId,
            e.Status,
            e.ApprovalDeadline,
            e.DesignerImageUrl,
            e.DesignerUploadedBy,
            e.DesignerUploadedAt
        )).ToList();
        return Ok(dtos);
    }

    [HttpPost("generate/{eventId}")]
    [EnableRateLimiting("AiGeneration")]
    public async Task<IActionResult> GenerateCampaign(Guid eventId)
    {
        var evt = await _context.Events.FirstOrDefaultAsync(e => e.Id == eventId);
        if (evt == null) return NotFound("Event not found");

        var existing = await _context.Campaigns.FirstOrDefaultAsync(c => c.EventId == eventId);
        if (existing != null)
        {
            return Conflict(new { Message = "Campaign already exists for this event", CampaignId = existing.CampaignId });
        }

        var aiCampaign = await _geminiService.GenerateFullCampaignAsync(
            evt.Title, evt.Description, evt.Location, evt.EventType, evt.StartTime, evt.EndTime);

        var campaign = CreateCampaignFromAi(evt, aiCampaign);
        _context.Campaigns.Add(campaign);
        await _context.SaveChangesAsync();

        return Ok(MapToCampaignDto(campaign));
    }

    [HttpPost("generate-all")]
    [EnableRateLimiting("BatchGeneration")]
    public async Task<IActionResult> GenerateAllCampaigns()
    {
        var events = await _context.Events.Where(e => e.Status == "Pending").OrderBy(e => e.Id).Take(20).ToListAsync();

        var existingEventIds = await _context.Campaigns.Select(c => c.EventId).ToHashSetAsync();

        int generatedCount = 0;

        foreach (var evt in events)
        {
            if (existingEventIds.Contains(evt.Id)) continue;

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                evt.Status = "Started";
                await _context.SaveChangesAsync();

                var aiCampaign = await _geminiService.GenerateFullCampaignAsync(
                    evt.Title, evt.Description, evt.Location, evt.EventType, evt.StartTime, evt.EndTime);

                var campaign = CreateCampaignFromAi(evt, aiCampaign);
                _context.Campaigns.Add(campaign);

                evt.Status = "Generated";
                await _context.SaveChangesAsync();
                await transaction.CommitAsync();
                generatedCount++;
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                _logger.LogError(ex, "[GenerateAll] Failed for event {EventId}", evt.Id);
                evt.Status = "Pending";
                await _context.SaveChangesAsync();
            }
        }

        return Ok(new { Message = $"{generatedCount} campaign(s) generated successfully" });
    }

    [HttpGet("campaigns")]
    [EnableRateLimiting("ReadOnly")]
    public IActionResult GetCampaigns(int skip = 0, int take = 50)
    {
        if (skip < 0) skip = 0;
        if (take < 1) take = 1;
        if (take > 100) take = 100;
        var campaigns = _context.Campaigns.AsNoTracking().OrderBy(c => c.CampaignId).Skip(skip).Take(take).ToList();
        var dtos = campaigns.Select(MapToCampaignDto).ToList();
        return Ok(dtos);
    }

    [HttpPut("update/{campaignId}")]
    [EnableRateLimiting("AiGeneration")]
    public async Task<IActionResult> UpdateCampaign(int campaignId, [FromBody] UpdateCampaignRequest request)
    {
        var campaign = await _context.Campaigns.FindAsync(campaignId);
        if (campaign == null) return NotFound("Campaign not found");

        campaign.CampaignPost = request.CampaignPost;
        campaign.Hashtags = request.Hashtags;
        campaign.CTA = request.CTA;
        campaign.ImagePrompt = request.ImagePrompt;

        await _context.SaveChangesAsync();
        return Ok(MapToCampaignDto(campaign));
    }

    [HttpPost("regenerate/{campaignId}")]
    [EnableRateLimiting("AiGeneration")]
    public async Task<IActionResult> RegenerateCampaign(int campaignId, [FromBody] RegenerateCampaignRequest request)
    {
        var campaign = await _context.Campaigns.FindAsync(campaignId);
        if (campaign == null) return NotFound("Campaign not found");

        var evt = await _context.Events.FirstOrDefaultAsync(e => e.Id == campaign.EventId);
        if (evt == null) return NotFound("Event not found");

        var regenerated = await _geminiService.RegenerateCampaignAsync(
            evt.Title, evt.Description, evt.Location, evt.EventType,
            evt.StartTime, evt.EndTime,
            campaign.CampaignPost, request.Feedback);

        campaign.CampaignPost = regenerated.Post;
        campaign.Hashtags = regenerated.Hashtags;
        campaign.CTA = regenerated.CTA;
        campaign.ImagePrompt = regenerated.ImagePrompt;

        await _context.SaveChangesAsync();
        return Ok(MapToCampaignDto(campaign));
    }

    [HttpGet("drafts")]
    [EnableRateLimiting("ReadOnly")]
    public IActionResult GetDraftCampaigns(int skip = 0, int take = 50)
    {
        if (skip < 0) skip = 0;
        if (take < 1) take = 1;
        if (take > 100) take = 100;
        var campaigns = _context.Campaigns.AsNoTracking().Where(c => c.Status == "Draft").OrderBy(c => c.CampaignId).Skip(skip).Take(take).ToList();
        var dtos = campaigns.Select(MapToCampaignDto).ToList();
        return Ok(dtos);
    }

    [HttpPost("generate-image/{campaignId}")]
    [EnableRateLimiting("ImageGeneration")]
    public async Task<IActionResult> GenerateImage(int campaignId)
    {
        var campaign = await _context.Campaigns.FindAsync(campaignId);
        if (campaign == null) return NotFound("Campaign not found");

        try
        {
            var imageUrl = await _imageService.GenerateImageAsync(campaign.ImagePrompt);
            campaign.ImageUrl = imageUrl;
            await _context.SaveChangesAsync();
            return Ok(MapToCampaignDto(campaign));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[GenerateImage] Failed");
            return BadRequest("Image generation failed. Please check logs for details.");
        }
    }

    private string SanitizeAiOutput(string input)
    {
        if (string.IsNullOrEmpty(input)) return input;
        return System.Text.RegularExpressions.Regex.Replace(input, "<.*?>", "").Trim();
    }

    private Campaign CreateCampaignFromAi(Event evt, GeminiCampaignResponse ai)
    {
        return new Campaign
        {
            EventId = evt.Id,
            CampaignPost = SanitizeAiOutput(ai.Post),
            Hashtags = SanitizeAiOutput(ai.Hashtags),
            CTA = SanitizeAiOutput(ai.CTA),
            ImagePrompt = SanitizeAiOutput(ai.ImagePrompt),
            Status = "Draft",
            CreatedAt = DateTime.UtcNow
        };
    }

    private CampaignDto MapToCampaignDto(Campaign c)
    {
        return new CampaignDto(
            c.CampaignId,
            c.EventId,
            c.CampaignPost,
            c.Hashtags,
            c.CTA,
            c.ImagePrompt,
            c.ImageUrl,
            c.Status,
            c.CreatedAt
        );
    }
}
