using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;
using SmartCenter.DAL.Enums;

namespace SmartCenter.BLL.Interfaces;

public interface ICenterSettingsService
{
    Task<CenterSettingsDto> GetSettingsAsync(CancellationToken ct = default);
    Task<ServiceResult> UpdateSettingsAsync(CenterSettingsDto dto, CancellationToken ct = default);
}

public interface IUserManagementService
{
    Task<PagedResult<UserListItemDto>> GetUsersAsync(
        string? search,
        string? roleFilter,
        bool includeDeleted,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default);

    Task<ServiceResult> SetActiveAsync(string userId, bool isActive, CancellationToken ct = default);
    Task<ServiceResult> SoftDeleteAsync(string userId, CancellationToken ct = default);
    Task<ServiceResult> RestoreAsync(string userId, CancellationToken ct = default);
    Task<ServiceResult<AssistantPermissionUpdateDto>> GetAssistantPermissionsAsync(string userId, CancellationToken ct = default);
    Task<ServiceResult> UpdateAssistantPermissionsAsync(AssistantPermissionUpdateDto dto, CancellationToken ct = default);
}

public interface IRegistrationRequestService
{
    Task<PagedResult<RegistrationRequestListDto>> GetRequestsAsync(
        RegistrationStatus? status,
        string? search,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default);

    Task<ServiceResult> SubmitPublicRequestAsync(
        string fullName,
        string email,
        string phone,
        RoleName requestedRole,
        string? notes,
        CancellationToken ct = default);

    Task<ServiceResult<string>> ApproveAsync(int requestId, RoleName assignedRole, string? resetUrlTemplate, CancellationToken ct = default);
    Task<ServiceResult> RejectAsync(int requestId, CancellationToken ct = default);
}

public interface IAuditLogQueryService
{
    Task<PagedResult<AuditLogDto>> GetLogsAsync(
        string? entityName,
        string? search,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default);
}

public interface IProfileService
{
    Task<ServiceResult<ProfileDto>> GetCurrentProfileAsync(CancellationToken ct = default);
    Task<ServiceResult> UpdateCurrentProfileAsync(string fullName, string? phoneNumber, CancellationToken ct = default);
}
