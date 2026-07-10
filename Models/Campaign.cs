namespace CampaignService.Models;

public class Campaign
{
    public int CampaignId { get; set; }

    public Guid EventId { get; set; }

    public string CampaignPost { get; set; } = string.Empty;

    public string Hashtags { get; set; } = string.Empty;

    public string CTA { get; set; } = string.Empty;

    public string ImagePrompt { get; set; } = string.Empty;

    public string ImageUrl { get; set; } = string.Empty;

    public string Status { get; set; } = "Draft";

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}