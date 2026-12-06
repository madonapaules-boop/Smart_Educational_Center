using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;

namespace SmartCenter.BLL.Interfaces;

// ═══════════ HANDOFF ═══════════════════════════════════════════════════════
// Task:        T3.2 | Owner: Dashboards, Reports & Public Site | Status: IN-PROGRESS
// What exists: BLL service contracts for 5 role dashboards, Reports Center
//              (financial, attendance, performance + PDF/Excel export), Public
//              website queries (zero PII), and Admin database backup export.
// ═══════════════════════════════════════════════════════════════════════════

public interface IDashboardService
{
    Task<ServiceResult<AdminDashboardDto>> GetAdminDashboardAsync(CancellationToken ct = default);
    Task<ServiceResult<TeacherDashboardDto>> GetTeacherDashboardAsync(CancellationToken ct = default);
    Task<ServiceResult<AssistantDashboardDto>> GetAssistantDashboardAsync(CancellationToken ct = default);
    Task<ServiceResult<StudentDashboardDto>> GetStudentDashboardAsync(CancellationToken ct = default);
    Task<ServiceResult<ParentDashboardDto>> GetParentDashboardAsync(CancellationToken ct = default);
}

public interface IReportService
{
    Task<ServiceResult<FinancialReportDto>> GetFinancialReportAsync(
        DateTime? fromDateCairo,
        DateTime? toDateCairo,
        int? groupId,
        CancellationToken ct = default);

    Task<ServiceResult<byte[]>> ExportFinancialExcelAsync(
        DateTime? fromDateCairo,
        DateTime? toDateCairo,
        int? groupId,
        CancellationToken ct = default);

    Task<ServiceResult<AttendanceReportDto>> GetAttendanceReportAsync(
        DateTime? fromDateCairo,
        DateTime? toDateCairo,
        int? groupId,
        CancellationToken ct = default);

    Task<ServiceResult<byte[]>> ExportAttendanceExcelAsync(
        DateTime? fromDateCairo,
        DateTime? toDateCairo,
        int? groupId,
        CancellationToken ct = default);

    Task<ServiceResult<PerformanceReportDto>> GetPerformanceReportAsync(
        int? groupId,
        CancellationToken ct = default);

    Task<ServiceResult<byte[]>> ExportPerformanceExcelAsync(
        int? groupId,
        CancellationToken ct = default);

    Task<IReadOnlyList<LookupOptionDto>> GetAccessibleGroupOptionsAsync(CancellationToken ct = default);
}

public interface IPublicSiteService
{
    Task<PublicHomeDto> GetHomeAsync(CancellationToken ct = default);
    Task<IReadOnlyList<PublicCourseCardDto>> GetCoursesAsync(CancellationToken ct = default);
    Task<IReadOnlyList<PublicTeacherCardDto>> GetTeachersAsync(CancellationToken ct = default);
    Task<IReadOnlyList<PublicScheduleRowDto>> GetScheduleAsync(CancellationToken ct = default);
    Task<CenterSettingsDto> GetContactAsync(CancellationToken ct = default);
}

public interface IBackupService
{
    Task<ServiceResult<BackupExportResultDto>> ExportDatabaseBackupAsync(string? ipAddress = null, CancellationToken ct = default);
    Task<IReadOnlyList<AuditLogDto>> GetRecentBackupLogsAsync(int take = 10, CancellationToken ct = default);
}
