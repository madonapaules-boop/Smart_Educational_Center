using SmartCenter.DAL.Enums;

namespace SmartCenter.BLL.Dtos;

public record NotificationDto(
    int Id,
    string Title,
    string Message,
    string? LinkUrl,
    NotificationType Type,
    bool IsRead,
    DateTime CreatedAt);

public record AuditLogDto(
    int Id,
    string UserId,
    string? UserEmail,
    string Action,
    string EntityName,
    string EntityId,
    string? OldValue,
    string? NewValue,
    DateTime Timestamp,
    string? IpAddress);

public class CenterSettingsDto
{
    public int Id { get; set; } = 1;
    public string Name { get; set; } = string.Empty;
    public string? LogoPath { get; set; }
    public string? PrimaryColor { get; set; }
    public string? SecondaryColor { get; set; }
    public string? ContactPhone { get; set; }
    public string? ContactEmail { get; set; }
    public string? Address { get; set; }
    public string CurrencyLabel { get; set; } = "EGP";
}

public record UserListItemDto(
    string Id,
    string FullName,
    string Email,
    string RoleName,
    bool IsActive,
    bool IsDeleted,
    DateTime CreatedAt,
    int? AssistantId,
    bool CanTakeAttendance,
    bool CanRecordPayments,
    bool CanViewStudents,
    bool CanManageSchedule,
    bool CanViewReports);

public class AssistantPermissionUpdateDto
{
    public string UserId { get; set; } = string.Empty;
    public bool CanTakeAttendance { get; set; }
    public bool CanRecordPayments { get; set; }
    public bool CanViewStudents { get; set; }
    public bool CanManageSchedule { get; set; }
    public bool CanViewReports { get; set; }
}

public record RegistrationRequestListDto(
    int Id,
    string FullName,
    string Email,
    string Phone,
    RoleName RequestedRole,
    string? Notes,
    RegistrationStatus Status,
    DateTime CreatedAt,
    DateTime? ReviewedAt);

public class ProfileDto
{
    public string UserId { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public string RoleName { get; set; } = string.Empty;
}

// AI DTOs (Part 5.6 / Part 6 / T1.4 ai-design.md)
public record RiskScoreResultDto(
    int StudentId,
    int? Score,
    RiskLevel? Level,
    IReadOnlyList<string> Reasons,
    AiMode Mode,
    DateTime ComputedAtUtc);

public record LectureSummaryDto(
    string Summary,
    IReadOnlyList<string> KeyTerms,
    AiMode Mode);

public record DraftQuestionDto(
    int TopicId,
    QuestionType Type,
    string Text,
    Difficulty Difficulty,
    IReadOnlyList<string> Options,
    int CorrectOptionIndex);

public record StudyPlanItemDto(
    string TopicName,
    decimal AccuracyPercent,
    int SuggestedWeeklyHours,
    string Reason);

public record StudyPlanDto(
    int StudentId,
    IReadOnlyList<StudyPlanItemDto> Items,
    AiMode Mode);

// Payment Gateway DTOs (Part 5.4 / T3.1)
public record PaymentIntentRequest(
    int SubscriptionId,
    int? InstallmentId,
    decimal Amount,
    string Currency,
    string CustomerName,
    string CustomerEmail,
    string CustomerPhone,
    string ReturnUrl);

public record PaymentIntentResult(
    bool Succeeded,
    string? RedirectUrl,
    string? ProviderTransactionId,
    string? ErrorMessage);

public record PaymentWebhookResult(
    bool IsValid,
    string ProviderTransactionId,
    bool IsPaid,
    decimal Amount);
