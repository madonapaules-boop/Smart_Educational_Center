using SmartCenter.DAL.Enums;

namespace SmartCenter.BLL.Dtos;

public record AnnouncementListItemDto(
    int Id,
    string Title,
    string Body,
    AnnouncementAudience Audience,
    int? GroupId,
    string? GroupName,
    RoleName? RoleName,
    string CreatedByName,
    DateTime CreatedAt);

public class AnnouncementCreateDto
{
    public string Title { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public AnnouncementAudience Audience { get; set; } = AnnouncementAudience.Center;
    public int? GroupId { get; set; }
    public RoleName? RoleName { get; set; }
    public bool SendEmail { get; set; }
}

public record StudentFeedbackListItemDto(
    int Id,
    int StudentId,
    string StudentName,
    int? GroupId,
    string? GroupName,
    int? TeacherId,
    string? TeacherName,
    int Rating,
    string? Comment,
    DateTime CreatedAt);

public class StudentFeedbackCreateDto
{
    public int GroupId { get; set; }
    public int Rating { get; set; } = 5;
    public string? Comment { get; set; }
}

// Parent Portal DTOs
public record ParentChildOverviewDto(
    int StudentId,
    string FullName,
    string StudentCode,
    string? GradeLevel,
    string Relationship,
    int ActiveGroupsCount,
    decimal AttendanceRatePercent,
    decimal? LatestQuizAveragePercent,
    decimal RemainingDues,
    int OverdueInstallmentsCount);

public record ChildAttendanceRowDto(
    DateTime SessionStartUtc,
    string GroupName,
    AttendanceStatus Status,
    DateTime? CheckedInAtUtc);

public record ChildGradeRowDto(
    string SourceType,
    string GroupName,
    string Title,
    decimal Score,
    decimal MaxScore,
    DateTime DateUtc);

public record ParentChildProgressDto(
    int StudentId,
    string FullName,
    string StudentCode,
    string? GradeLevel,
    decimal AttendanceRatePercent,
    IReadOnlyList<string> ActiveGroupNames,
    IReadOnlyList<ChildAttendanceRowDto> RecentAttendance,
    IReadOnlyList<ChildGradeRowDto> Grades);

public record ParentDueItemDto(
    int SubscriptionId,
    int? InstallmentId,
    int StudentId,
    string StudentName,
    string GroupName,
    decimal TotalNetAmount,
    decimal PaidAmount,
    decimal RemainingAmount,
    DateTime? DueDateUtc,
    bool IsOverdue,
    string StatusLabel,
    string? WhatsAppReminderUrl);

public record ParentReceiptItemDto(
    int PaymentId,
    int SubscriptionId,
    string StudentName,
    string GroupName,
    decimal Amount,
    PaymentMethod Method,
    string? ReceiptNumber,
    DateTime PaidAtUtc);

public record OnlineCheckoutStartResult(
    int PaymentId,
    string ProviderTransactionId,
    string RedirectUrl);
