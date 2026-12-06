using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;

namespace SmartCenter.BLL.Interfaces;

// ═══════════ HANDOFF ═══════════════════════════════════════════════════════
// Task:        T2.3 | Owner: Attendance, Content & Assignments | Status: IN-PROGRESS
// What exists: BLL service contracts for Attendance (manual + QR + history/rates
//              + absence report), Lectures, and Assignments/Submissions/Grading.
// ═══════════════════════════════════════════════════════════════════════════

public interface IAttendanceService
{
    Task<ServiceResult<PagedResult<AttendanceSessionSummaryDto>>> GetSessionsPagedAsync(
        int? groupId,
        DateTime? fromDateCairo,
        DateTime? toDateCairo,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default);

    Task<ServiceResult<AttendanceSheetDto>> GetAttendanceSheetAsync(int sessionId, CancellationToken ct = default);

    Task<ServiceResult<int>> SaveManualAttendanceAsync(ManualAttendanceSaveDto dto, CancellationToken ct = default);

    Task<ServiceResult<QrCheckInOutcomeDto>> CheckInByQrAsync(
        int sessionId,
        string qrTokenOrCode,
        CancellationToken ct = default);

    Task<ServiceResult<PagedResult<AttendanceHistoryRowDto>>> GetHistoryPagedAsync(
        int? groupId,
        int? studentId,
        DateTime? fromDateCairo,
        DateTime? toDateCairo,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default);

    Task<ServiceResult<IReadOnlyList<StudentAttendanceRateDto>>> GetRatesAsync(
        int? groupId,
        int? studentId,
        DateTime? fromDateCairo,
        DateTime? toDateCairo,
        CancellationToken ct = default);

    Task<ServiceResult<PagedResult<AbsenceReportRowDto>>> GetAbsenceReportPagedAsync(
        int? groupId,
        DateTime? fromDateCairo,
        DateTime? toDateCairo,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default);

    Task<IReadOnlyList<LookupOptionDto>> GetAccessibleGroupOptionsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<LookupOptionDto>> GetCheckInSessionOptionsAsync(CancellationToken ct = default);
}

public interface ILectureService
{
    Task<PagedResult<LectureListItemDto>> GetPagedAsync(
        string? search,
        int? groupId,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default);

    Task<ServiceResult<LectureDetailDto>> GetByIdAsync(int id, CancellationToken ct = default);
    Task<ServiceResult<int>> CreateAsync(LectureFormDto dto, CancellationToken ct = default);
    Task<ServiceResult> UpdateAsync(LectureFormDto dto, CancellationToken ct = default);
    Task<ServiceResult> DeleteAsync(int id, CancellationToken ct = default);
    Task<ServiceResult<StoredFileDownloadDto>> GetFileForDownloadAsync(int id, CancellationToken ct = default);
    Task<IReadOnlyList<LookupOptionDto>> GetManageableGroupOptionsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<LookupOptionDto>> GetAccessibleGroupOptionsAsync(CancellationToken ct = default);
}

public interface IAssignmentService
{
    Task<PagedResult<AssignmentListItemDto>> GetPagedAsync(
        string? search,
        int? groupId,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default);

    Task<ServiceResult<AssignmentDetailDto>> GetByIdAsync(int id, CancellationToken ct = default);
    Task<ServiceResult<int>> CreateAsync(AssignmentFormDto dto, CancellationToken ct = default);
    Task<ServiceResult> UpdateAsync(AssignmentFormDto dto, CancellationToken ct = default);
    Task<ServiceResult<int>> SubmitAsync(AssignmentSubmitDto dto, CancellationToken ct = default);
    Task<ServiceResult<AssignmentSubmissionDto>> GetSubmissionForGradingAsync(int submissionId, CancellationToken ct = default);
    Task<ServiceResult> GradeSubmissionAsync(AssignmentGradeDto dto, CancellationToken ct = default);
    Task<ServiceResult<StoredFileDownloadDto>> GetSubmissionFileForDownloadAsync(int submissionId, CancellationToken ct = default);
    Task<IReadOnlyList<LookupOptionDto>> GetManageableGroupOptionsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<LookupOptionDto>> GetAccessibleGroupOptionsAsync(CancellationToken ct = default);
}
