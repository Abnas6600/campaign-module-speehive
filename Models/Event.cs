namespace CampaignService.Models
{
    public class Event
    {
        public Guid Id { get; set; } = Guid.NewGuid();

        public string Title { get; set; } = string.Empty;

        public string Description { get; set; } = string.Empty;

        public DateTime StartTime { get; set; } = DateTime.UtcNow;

        public DateTime EndTime { get; set; } = DateTime.UtcNow;

        public string Location { get; set; } = string.Empty;

        public string EventType { get; set; } = string.Empty;

        public string GoogleEventId { get; set; } = string.Empty;

        public string Status { get; set; } = "Pending";

        public DateTime? ApprovalDeadline { get; set; }

        public string? DesignerImageUrl { get; set; }

        public Guid? DesignerUploadedBy { get; set; }   // <-- FIX

        public DateTime? DesignerUploadedAt { get; set; }
    }
}