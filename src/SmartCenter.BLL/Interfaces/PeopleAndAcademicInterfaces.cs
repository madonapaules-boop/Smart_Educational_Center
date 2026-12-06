using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;
using SmartCenter.DAL.Enums;

namespace SmartCenter.BLL.Interfaces;

public interface IStudentService
{
    Task<PagedResult<StudentListItemDto>> GetPagedAsync(
        string? search,
        string? gradeLevel,
        bool includeDeleted,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default);

    Task<ServiceResult<StudentDetailDto>> GetByIdAsync(int id, CancellationToken ct = default);
    Task<ServiceResult<StudentQrCardDto>> GetQrCardAsync(int studentId, CancellationToken ct = default);
    Task<ServiceResult<StudentQrCardDto>> GetMyQrCardAsync(CancellationToken ct = default);
    Task<ServiceResult<int>> CreateAsync(StudentCreateDto dto, CancellationToken ct = default);
    Task<ServiceResult> UpdateAsync(StudentUpdateDto dto, CancellationToken ct = default);
    Task<ServiceResult> SoftDeleteAsync(int id, CancellationToken ct = default);
    Task<ServiceResult> RestoreAsync(int id, CancellationToken ct = default);
    byte[] GenerateQrCodePng(string qrToken);
    byte[] GenerateImportTemplateExcel();
    Task<ServiceResult<StudentImportResultDto>> ImportFromExcelAsync(Stream xlsxStream, CancellationToken ct = default);
    Task<IReadOnlyList<LookupOptionDto>> GetActiveStudentOptionsAsync(CancellationToken ct = default);
}

public interface IParentService
{
    Task<PagedResult<ParentListItemDto>> GetPagedAsync(
        string? search,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default);

    Task<ServiceResult<ParentDetailDto>> GetByIdAsync(int id, CancellationToken ct = default);
    Task<ServiceResult<int>> CreateAsync(ParentCreateDto dto, CancellationToken ct = default);
    Task<ServiceResult> UpdateAsync(ParentUpdateDto dto, CancellationToken ct = default);
    Task<ServiceResult> LinkStudentAsync(int parentId, int studentId, string relationship, CancellationToken ct = default);
    Task<ServiceResult> UnlinkStudentAsync(int parentId, int studentId, CancellationToken ct = default);
}

public interface ITeacherService
{
    Task<PagedResult<TeacherListItemDto>> GetPagedAsync(
        string? search,
        bool? isActive,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default);

    Task<ServiceResult<TeacherDetailDto>> GetByIdAsync(int id, CancellationToken ct = default);
    Task<ServiceResult<int>> CreateAsync(TeacherCreateDto dto, CancellationToken ct = default);
    Task<ServiceResult> UpdateAsync(TeacherUpdateDto dto, CancellationToken ct = default);
    Task<IReadOnlyList<LookupOptionDto>> GetActiveTeacherOptionsAsync(CancellationToken ct = default);
}

public interface IAssistantService
{
    Task<PagedResult<AssistantListItemDto>> GetPagedAsync(
        string? search,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default);

    Task<ServiceResult<AssistantListItemDto>> GetByIdAsync(int id, CancellationToken ct = default);
    Task<ServiceResult<int>> CreateAsync(AssistantCreateDto dto, CancellationToken ct = default);
    Task<ServiceResult> UpdateAsync(AssistantUpdateDto dto, CancellationToken ct = default);
}

public interface IAcademicTermService
{
    Task<PagedResult<AcademicTermDto>> GetPagedAsync(string? search, int pageNumber, int pageSize, CancellationToken ct = default);
    Task<IReadOnlyList<LookupOptionDto>> GetTermOptionsAsync(CancellationToken ct = default);
    Task<ServiceResult<AcademicTermFormDto>> GetByIdAsync(int id, CancellationToken ct = default);
    Task<ServiceResult<int>> CreateAsync(AcademicTermFormDto dto, CancellationToken ct = default);
    Task<ServiceResult> UpdateAsync(AcademicTermFormDto dto, CancellationToken ct = default);
    Task<ServiceResult> SetCurrentAsync(int id, CancellationToken ct = default);
}

public interface ICourseService
{
    Task<PagedResult<CourseDto>> GetPagedAsync(string? search, string? gradeLevel, int pageNumber, int pageSize, CancellationToken ct = default);
    Task<IReadOnlyList<LookupOptionDto>> GetCourseOptionsAsync(CancellationToken ct = default);
    Task<ServiceResult<CourseFormDto>> GetByIdAsync(int id, CancellationToken ct = default);
    Task<ServiceResult<int>> CreateAsync(CourseFormDto dto, CancellationToken ct = default);
    Task<ServiceResult> UpdateAsync(CourseFormDto dto, CancellationToken ct = default);
    Task<ServiceResult> DeleteAsync(int id, CancellationToken ct = default);
}

public interface IRoomService
{
    Task<PagedResult<RoomDto>> GetPagedAsync(string? search, bool? isActive, int pageNumber, int pageSize, CancellationToken ct = default);
    Task<IReadOnlyList<LookupOptionDto>> GetActiveRoomOptionsAsync(CancellationToken ct = default);
    Task<ServiceResult<RoomFormDto>> GetByIdAsync(int id, CancellationToken ct = default);
    Task<ServiceResult<int>> CreateAsync(RoomFormDto dto, CancellationToken ct = default);
    Task<ServiceResult> UpdateAsync(RoomFormDto dto, CancellationToken ct = default);
}

public interface IGroupService
{
    Task<PagedResult<GroupListItemDto>> GetPagedAsync(
        string? search,
        int? courseId,
        int? teacherId,
        bool? isActive,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default);

    Task<ServiceResult<GroupDetailDto>> GetByIdAsync(int id, CancellationToken ct = default);
    Task<ServiceResult<int>> CreateAsync(GroupFormDto dto, CancellationToken ct = default);
    Task<ServiceResult> UpdateAsync(GroupFormDto dto, CancellationToken ct = default);
    Task<ServiceResult<GroupScheduleCreatedDto>> AddScheduleAsync(GroupScheduleCreateDto dto, CancellationToken ct = default);
    Task<ServiceResult> DeleteScheduleAsync(int scheduleId, CancellationToken ct = default);
    Task<ServiceResult<EnrollmentOutcomeDto>> EnrollStudentAsync(int groupId, int studentId, CancellationToken ct = default);
    Task<ServiceResult<int?>> DropEnrollmentAsync(int enrollmentId, CancellationToken ct = default);
    Task<ServiceResult<int?>> TransferStudentAsync(int enrollmentId, int targetGroupId, CancellationToken ct = default);
    Task<ServiceResult> PromoteWaitlistEntryAsync(int waitlistEntryId, CancellationToken ct = default);
    Task<ServiceResult> CancelWaitlistEntryAsync(int waitlistEntryId, CancellationToken ct = default);
    Task<IReadOnlyList<LookupOptionDto>> GetActiveGroupOptionsAsync(CancellationToken ct = default);
}

public interface ISessionService
{
    Task<PagedResult<SessionListItemDto>> GetPagedAsync(
        int? groupId,
        SessionStatus? status,
        DateTime? fromDateCairo,
        DateTime? toDateCairo,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default);

    Task<ServiceResult<SessionListItemDto>> GetByIdAsync(int id, CancellationToken ct = default);
    Task<ServiceResult> CancelAsync(int sessionId, string? notes, CancellationToken ct = default);
    Task<ServiceResult> RescheduleAsync(SessionRescheduleDto dto, CancellationToken ct = default);
    Task<ServiceResult<int>> CreateMakeupAsync(SessionMakeupDto dto, CancellationToken ct = default);
}

public interface ICalendarService
{
    Task<ServiceResult<WeeklyCalendarDto>> GetWeeklyCalendarAsync(
        DateTime? weekDateCairo,
        int? groupId,
        int? teacherId,
        int? roomId,
        int? studentId,
        CancellationToken ct = default);
}
