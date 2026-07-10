using System;

namespace CampaignService.DTOs;

public record CampaignDto(
    int CampaignId,
    Guid EventId,
    string CampaignPost,
    string Hashtags,
    string CTA,
    string ImagePrompt,
    string ImageUrl,
    string Status,
    DateTime CreatedAt
);
