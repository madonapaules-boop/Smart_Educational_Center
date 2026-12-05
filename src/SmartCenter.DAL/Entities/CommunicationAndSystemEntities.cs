using SmartCenter.DAL.Enums;

namespace SmartCenter.DAL.Entities;

public class Notification : CenterScopedEntity
{
    public string UserId { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string? LinkUrl { get; set; }
    public NotificationType Type { get; set; } = NotificationType.System;
    public bool IsRead { get; set; }
    public bool EmailSent { get; set; }

    public ApplicationUser User { get; set; } = null!;
}

public class Announcement : CenterScopedEntity
{
    public string Title { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public AnnouncementAudience Audience { get; set; } = AnnouncementAudience.Center;
    public int? GroupId { get; set; }
    public RoleName? RoleName { get; set; }
    public string CreatedBy { get; set; } = string.Empty;

    public Group? Group { get; set; }
    public ApplicationUser Creator { get; set; } = null!;
}

public class StudentFeedback : CenterScopedEntity
{
    public int StudentId { get; set; }
    public int? TeacherId { get; set; }
    public int? GroupId { get; set; }
    public int Rating { get; set; }
    public string? Comment { get; set; }

    public Student Student { get; set; } = null!;
    public Teacher? Teacher { get; set; }
    public Group? Group { get; set; }
}

public class AuditLog : BaseEntity, ICenterScoped
{
    public int CenterId { get; set; } = 1;
    public string UserId { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public string EntityName { get; set; } = string.Empty;
    public string EntityId { get; set; } = string.Empty;
    public string? OldValue { get; set; }
    public string? NewValue { get; set; }
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
    public string? IpAddress { get; set; }
}

public class StudentRiskSnapshot : CenterScopedEntity
{
    public int StudentId { get; set; }
    public int? Score { get; set; }
    public RiskLevel? Level { get; set; }
    public string ReasonsJson { get; set; } = "[]";
    public DateTime ComputedAt { get; set; } = DateTime.UtcNow;
    public AiMode Mode { get; set; } = AiMode.Local;

    public Student Student { get; set; } = null!;
}

public class AiRequestLog : CenterScopedEntity
{
    public AiRequestType Type { get; set; }
    public AiMode Mode { get; set; } = AiMode.Local;
    public bool Success { get; set; }
    public int DurationMs { get; set; }
    public string? ErrorMessage { get; set; }
}
