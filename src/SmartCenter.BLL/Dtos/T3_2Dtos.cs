using SmartCenter.DAL.Enums;

namespace SmartCenter.BLL.Dtos;

// ═══════════ HANDOFF ═══════════════════════════════════════════════════════
// Task:        T3.2 | Owner: Dashboards, Reports & Public Site | Status: IN-PROGRESS
// What exists: DTOs for 5 role dashboards, Reports Center (financial, attendance,
//              performance), Public website catalog/schedule/contact, and Admin
//              database backup export.
// ═══════════════════════════════════════════════════════════════════════════

public record DashboardSessionItemDto(
    int SessionId,
    int GroupId,
    string GroupName,
    string CourseName,
    string TeacherName,
    string? RoomName,
    DateTime StartAtUtc,
    DateTime EndAtUtc,
    SessionStatus Status);

public record DashboardPendingAssignmentDto(
    int AssignmentId,
    string Title,
    string GroupName,
    DateTime DueDateUtc,
    decimal MaxScore);

public record DashboardAvailableQuizDto(
    int QuizId,
    string Title,
    string GroupName,
    QuizType Type,
    int DurationMinutes,
    DateTime EndAtUtc,
    int AttemptsUsed,
    int MaxAttempts);

public record DashboardRecentGradeDto(
    string SourceType,
    string Title,
    string GroupName,
    decimal Score,
    decimal MaxScore,
    DateTime DateUtc);

public record DashboardRiskAlertDto(
    int StudentId,
    string StudentName,
    string StudentCode,
    int? Score,
    RiskLevel? Level,
    DateTime ComputedAtUtc);

public class AdminDashboardDto
{
    public int ActiveStudentsCount { get; set; }
    public int ActiveGroupsCount { get; set; }
    public int TodaySessionsCount { get; set; }
    public decimal OverallAttendanceRatePercent { get; set; }
    public decimal MonthlyIncome { get; set; }
    public decimal OverdueTotal { get; set; }
    public int HighRiskStudentsCount { get; set; }
    public int PendingRegistrationsCount { get; set; }
    public string CurrencyLabel { get; set; } = "EGP";
    public IReadOnlyList<DashboardSessionItemDto> TodaySessions { get; set; } = Array.Empty<DashboardSessionItemDto>();
    public IReadOnlyList<DashboardRiskAlertDto> HighRiskAlerts { get; set; } = Array.Empty<DashboardRiskAlertDto>();
}

public class TeacherDashboardDto
{
    public int OwnGroupsCount { get; set; }
    public int TodaySessionsCount { get; set; }
    public int PendingAssignmentGradingsCount { get; set; }
    public int PendingWrittenQuizGradingsCount { get; set; }
    public int AtRiskStudentsCount { get; set; }
    public IReadOnlyList<DashboardSessionItemDto> TodaySessions { get; set; } = Array.Empty<DashboardSessionItemDto>();
    public IReadOnlyList<DashboardRiskAlertDto> AtRiskStudents { get; set; } = Array.Empty<DashboardRiskAlertDto>();
}

public class AssistantDashboardDto
{
    public int TodaySessionsCount { get; set; }
    public int OpenOverdueInstallmentsCount { get; set; }
    public bool CanTakeAttendance { get; set; }
    public bool CanRecordPayments { get; set; }
    public bool CanViewStudents { get; set; }
    public bool CanManageSchedule { get; set; }
    public bool CanViewReports { get; set; }
    public IReadOnlyList<DashboardSessionItemDto> TodaySessions { get; set; } = Array.Empty<DashboardSessionItemDto>();
}

public class StudentDashboardDto
{
    public int EnrolledGroupsCount { get; set; }
    public decimal AttendanceRatePercent { get; set; }
    public decimal RemainingDues { get; set; }
    public string CurrencyLabel { get; set; } = "EGP";
    public int UnreadNotificationsCount { get; set; }
    public IReadOnlyList<DashboardSessionItemDto> UpcomingSessions { get; set; } = Array.Empty<DashboardSessionItemDto>();
    public IReadOnlyList<DashboardPendingAssignmentDto> PendingAssignments { get; set; } = Array.Empty<DashboardPendingAssignmentDto>();
    public IReadOnlyList<DashboardAvailableQuizDto> AvailableQuizzes { get; set; } = Array.Empty<DashboardAvailableQuizDto>();
    public IReadOnlyList<DashboardRecentGradeDto> RecentGrades { get; set; } = Array.Empty<DashboardRecentGradeDto>();
}

public class ParentDashboardDto
{
    public string CurrencyLabel { get; set; } = "EGP";
    public int UnreadNotificationsCount { get; set; }
    public IReadOnlyList<ParentChildOverviewDto> Children { get; set; } = Array.Empty<ParentChildOverviewDto>();
}

// ── Reports Center DTOs (FR42) ─────────────────────────────────────────────

public record FinancialReportPaymentRowDto(
    int PaymentId,
    string ReceiptNumber,
    string StudentName,
    string StudentCode,
    string GroupName,
    decimal Amount,
    PaymentMethod Method,
    PaymentStatus Status,
    DateTime PaidAtUtc);

public class FinancialReportDto
{
    public DateTime FromDateCairo { get; set; }
    public DateTime ToDateCairo { get; set; }
    public int? GroupId { get; set; }
    public string CurrencyLabel { get; set; } = "EGP";
    public decimal TotalCollected { get; set; }
    public decimal TotalRefunded { get; set; }
    public decimal NetRevenue { get; set; }
    public decimal TotalExpenses { get; set; }
    public decimal NetProfitOrLoss { get; set; }
    public decimal TotalOverdue { get; set; }
    public IReadOnlyList<FinancialReportPaymentRowDto> Payments { get; set; } = Array.Empty<FinancialReportPaymentRowDto>();
}

public record AttendanceReportRowDto(
    int StudentId,
    string StudentName,
    string StudentCode,
    int GroupId,
    string GroupName,
    int TotalSessions,
    int PresentCount,
    int LateCount,
    int AbsentCount,
    int ExcusedCount,
    decimal AttendanceRatePercent);

public class AttendanceReportDto
{
    public DateTime FromDateCairo { get; set; }
    public DateTime ToDateCairo { get; set; }
    public int? GroupId { get; set; }
    public int TotalRecords { get; set; }
    public decimal OverallAttendanceRatePercent { get; set; }
    public IReadOnlyList<AttendanceReportRowDto> Rows { get; set; } = Array.Empty<AttendanceReportRowDto>();
}

public record PerformanceReportRowDto(
    int StudentId,
    string StudentName,
    string StudentCode,
    int GroupId,
    string GroupName,
    decimal? AssignmentAveragePercent,
    decimal? QuizAveragePercent,
    decimal? ManualAveragePercent,
    decimal? OverallAveragePercent,
    RiskLevel? LatestRiskLevel);

public class PerformanceReportDto
{
    public int? GroupId { get; set; }
    public decimal? GroupOverallAveragePercent { get; set; }
    public IReadOnlyList<PerformanceReportRowDto> Rows { get; set; } = Array.Empty<PerformanceReportRowDto>();
}

// ── Public Website DTOs (FR54 - Zero PII) ──────────────────────────────────

public record PublicCourseCardDto(
    int Id,
    string Name,
    string? Code,
    string? GradeLevel,
    string? Description,
    int ActiveGroupsCount);

public record PublicTeacherCardDto(
    int Id,
    string FullName,
    string? Specialization,
    int ActiveGroupsCount);

public record PublicScheduleRowDto(
    string GroupName,
    string CourseName,
    string TeacherName,
    string RoomName,
    DayOfWeek DayOfWeek,
    TimeSpan StartTime,
    TimeSpan EndTime,
    string? Level);

public class PublicHomeDto
{
    public CenterSettingsDto Center { get; set; } = new();
    public int ActiveCoursesCount { get; set; }
    public int ActiveTeachersCount { get; set; }
    public int ActiveGroupsCount { get; set; }
    public IReadOnlyList<PublicCourseCardDto> FeaturedCourses { get; set; } = Array.Empty<PublicCourseCardDto>();
}

public record BackupExportResultDto(
    string FileName,
    byte[] ZipBytes,
    int TotalTablesExported,
    int TotalRowsExported);
