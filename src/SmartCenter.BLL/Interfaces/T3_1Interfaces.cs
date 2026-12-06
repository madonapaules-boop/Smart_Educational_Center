using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;
using SmartCenter.DAL.Enums;

namespace SmartCenter.BLL.Interfaces;

public interface IAnnouncementService
{
    Task<PagedResult<AnnouncementListItemDto>> GetPagedAsync(string? search, int pageNumber, int pageSize, CancellationToken ct = default);
    Task<ServiceResult<int>> CreateAndBroadcastAsync(AnnouncementCreateDto dto, CancellationToken ct = default);
}

public interface IFeedbackService
{
    Task<PagedResult<StudentFeedbackListItemDto>> GetPagedAsync(int? groupId, int pageNumber, int pageSize, CancellationToken ct = default);
    Task<ServiceResult<int>> SubmitAsync(StudentFeedbackCreateDto dto, CancellationToken ct = default);
}

public interface IParentPortalService
{
    Task<IReadOnlyList<ParentChildOverviewDto>> GetMyChildrenAsync(CancellationToken ct = default);
    Task<ServiceResult<ParentChildProgressDto>> GetChildProgressAsync(int studentId, CancellationToken ct = default);
    Task<IReadOnlyList<ParentDueItemDto>> GetMyDuesAsync(CancellationToken ct = default);
    Task<IReadOnlyList<ParentReceiptItemDto>> GetMyReceiptsAsync(CancellationToken ct = default);
}

public interface IOnlinePaymentService
{
    Task<ServiceResult<OnlineCheckoutStartResult>> InitiateOnlinePaymentAsync(
        int subscriptionId,
        int? installmentId,
        decimal amount,
        string returnBaseUrl,
        CancellationToken ct = default);

    Task<ServiceResult<int>> ProcessWebhookAsync(
        string payload,
        string hmacHeader,
        CancellationToken ct = default);
}
