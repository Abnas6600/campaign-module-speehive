using CampaignService.Data;
using CampaignService.Models;
using CampaignService.Services;
using Microsoft.EntityFrameworkCore;

namespace CampaignService.BackgroundJobs;

public class CampaignGenerationJob : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private readonly ILogger<CampaignGenerationJob> _logger;

    public CampaignGenerationJob(IServiceScopeFactory scopeFactory, ILogger<CampaignGenerationJob> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!await _lock.WaitAsync(0, stoppingToken))
            return;

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    using var scope = _scopeFactory.CreateScope();

                    var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    var gemini = scope.ServiceProvider.GetRequiredService<GeminiService>();
                    var imageService = scope.ServiceProvider.GetRequiredService<ImageGenerationService>();

                    // Capped event query (Phase 7.3)
                    var events = await context.Events
                        .Where(e =>
                            e.ApprovalDeadline.HasValue &&
                            e.ApprovalDeadline.Value <= DateTime.UtcNow &&
                            e.Status == "Pending")
                        .OrderBy(e => e.ApprovalDeadline)
                        .Take(20)
                        .ToListAsync(stoppingToken);

                    // Concurrency limit for AI calls (Phase 6.2)
                    var aiSemaphore = new SemaphoreSlim(3, 3);

                    foreach (var evt in events)
                    {
                        bool campaignExists = await context.Campaigns
                            .AnyAsync(c => c.EventId == evt.Id, stoppingToken);

                        if (campaignExists)
                            continue;

                        // Generation started
                        evt.Status = "Started";
                        await context.SaveChangesAsync(stoppingToken);

                        await aiSemaphore.WaitAsync(stoppingToken);
                        try
                        {
                            var aiCampaign = await gemini.GenerateFullCampaignAsync(
                                evt.Title,
                                evt.Description,
                                evt.Location,
                                evt.EventType,
                                evt.StartTime,
                                evt.EndTime,
                                stoppingToken);

                            var campaign = new Campaign
                            {
                                EventId = evt.Id,
                                CampaignPost = aiCampaign.Post,
                                Hashtags = aiCampaign.Hashtags,
                                CTA = aiCampaign.CTA,
                                ImagePrompt = aiCampaign.ImagePrompt,
                                Status = "Draft",
                                CreatedAt = DateTime.UtcNow
                            };

                            if (!string.IsNullOrEmpty(evt.DesignerImageUrl))
                            {
                                campaign.ImageUrl = evt.DesignerImageUrl;
                                campaign.Status = "Generated";
                                _logger.LogInformation("[CampaignGen] Using designer image for event {EventId}", evt.Id);
                            }

                            context.Campaigns.Add(campaign);
                        }
                        catch (Exception ex)
                        {
                            _logger.LogError(ex, "[CampaignGen] Failed for event {EventId}", evt.Id);
                            evt.Status = "Pending";
                            await context.SaveChangesAsync(stoppingToken);
                        }
                        finally
                        {
                            aiSemaphore.Release();
                        }
                    }

                    await context.SaveChangesAsync(stoppingToken);

                    // Generate AI images for campaigns that don't have one yet (Capped query - Phase 6.3)
                    var campaignsNeedingImages = await context.Campaigns
                        .Where(c => c.Status == "Draft")
                        .OrderBy(c => c.CampaignId)
                        .Take(10)
                        .ToListAsync(stoppingToken);

                    foreach (var campaign in campaignsNeedingImages)
                    {
                        if (string.IsNullOrWhiteSpace(campaign.ImagePrompt))
                        {
                            _logger.LogWarning("[ImageGen] Skipping campaign {CampaignId}: ImagePrompt is empty.", campaign.CampaignId);
                            continue;
                        }

                        try
                        {
                            var imageUrl = await imageService.GenerateImageAsync(campaign.ImagePrompt, stoppingToken);
                            campaign.ImageUrl = imageUrl;
                            campaign.Status = "Generated";
                        }
                        catch (Exception ex)
                        {
                            _logger.LogError(ex, "[ImageGen] Failed for campaign {CampaignId}", campaign.CampaignId);

                            if (IsDashScopeImageGenError(ex))
                            {
                                _logger.LogWarning("[ImageGen] DashScope image generation error for campaign {CampaignId}. Setting status to 'Generated'.", campaign.CampaignId);
                                campaign.Status = "Generated";
                            }
                            else
                            {
                                _logger.LogInformation("[ImageGen] Cloudinary or non-DashScope error for campaign {CampaignId}. Status remains 'Draft' for retry.", campaign.CampaignId);
                            }
                        }
                    }

                    await context.SaveChangesAsync(stoppingToken);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "[CampaignJob] Transient DB error. Retrying next cycle.");
                }

                await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);
            }
        }
        finally
        {
            _lock.Release();
        }
    }

    private static bool IsDashScopeImageGenError(Exception ex)
    {
        if (ex == null || string.IsNullOrWhiteSpace(ex.Message))
            return false;

        // If the error comes specifically from Cloudinary upload failure, exclude it (keep as Draft)
        if (ex.Message.Contains("Cloudinary", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        // Any error originating from DashScope / Image Generation side
        return true;
    }
}