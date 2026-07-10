using System.ComponentModel.DataAnnotations;

namespace CampaignService.Models;

public class UpdateCampaignRequest
{
    [Required]
    [MaxLength(5000)]
    public string CampaignPost { get; set; } = string.Empty;

    [Required]
    [MaxLength(500)]
    public string Hashtags { get; set; } = string.Empty;

    [Required]
    [MaxLength(200)]
    public string CTA { get; set; } = string.Empty;

    [Required]
    [MaxLength(1000)]
    public string ImagePrompt { get; set; } = string.Empty;
}
