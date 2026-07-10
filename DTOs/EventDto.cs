using System;

namespace CampaignService.DTOs;

public record EventDto(
    Guid Id,
    string Title,
    string Description,
    DateTime StartTime,
    DateTime EndTime,
    string Location,
    string EventType,
    string GoogleEventId,
    string Status,
    DateTime? ApprovalDeadline,
    string? DesignerImageUrl,
    Guid? DesignerUploadedBy,
    DateTime? DesignerUploadedAt
);
