using System.ComponentModel.DataAnnotations;

namespace CampaignService.Models;

public class RegenerateCampaignRequest
{
    [Required]
    [MaxLength(2000)]
    public string Feedback { get; set; } = string.Empty;
}
