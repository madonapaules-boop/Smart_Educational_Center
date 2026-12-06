using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;
using SmartCenter.DAL.Enums;

namespace SmartCenter.BLL.Interfaces;

// ═══════════ HANDOFF ═══════════════════════════════════════════════════════
// Task:        T2.5 | Owner: Finance Core | Status: IN-PROGRESS
// What exists: Service interfaces for Subscription Plans, Subscriptions &
//              Installments (with overdue evaluation & reminders), Payments &
//              Refunds, Expenses & Profit/Loss, and Teacher Revenue-Share Rules.
// Used by:     T2.5 controllers, T3.1 (Parent portal & online payment),
//              T3.2 (Dashboards & reports), T3.3 (Risk Score overdue factor).
// ═══════════════════════════════════════════════════════════════════════════

public interface ISubscriptionPlanService
{
    Task<PagedResult<SubscriptionPlanListItemDto>> GetPagedAsync(
        string? search,
        PlanBillingMode? billingMode,
        bool? isActive,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default);

    Task<ServiceResult<SubscriptionPlanFormDto>> GetForEditAsync(int id, CancellationToken ct = default);
    Task<ServiceResult<int>> CreateAsync(SubscriptionPlanFormDto dto, CancellationToken ct = default);
    Task<ServiceResult> UpdateAsync(SubscriptionPlanFormDto dto, CancellationToken ct = default);
    Task<ServiceResult> ToggleActiveAsync(int id, CancellationToken ct = default);
    Task<IReadOnlyList<LookupOptionDto>> GetActivePlanOptionsAsync(CancellationToken ct = default);
}

public interface ISubscriptionService
{
    Task<PagedResult<SubscriptionListItemDto>> GetPagedAsync(
        string? search,
        int? studentId,
        int? groupId,
        SubscriptionStatus? status,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default);

    Task<ServiceResult<SubscriptionDetailDto>> GetByIdAsync(int id, CancellationToken ct = default);
    Task<ServiceResult<SubscriptionFormDto>> GetForEditAsync(int id, CancellationToken ct = default);
    Task<ServiceResult<int>> CreateAsync(SubscriptionFormDto dto, CancellationToken ct = default);
    Task<ServiceResult> UpdateAsync(SubscriptionFormDto dto, CancellationToken ct = default);
    Task<ServiceResult> CancelAsync(int id, string rowVersionBase64, CancellationToken ct = default);

    Task<ServiceResult> GenerateInstallmentsAsync(InstallmentPlanGenerateDto dto, CancellationToken ct = default);
    Task<int> EvaluateOverdueAsync(CancellationToken ct = default);

    Task<PagedResult<OverdueSubscriptionDto>> GetOverduePagedAsync(
        string? search,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default);

    Task<ServiceResult<OverdueReminderBatchResultDto>> SendOverdueRemindersAsync(
        int? subscriptionId = null,
        CancellationToken ct = default);

    Task<IReadOnlyList<LookupOptionDto>> GetStudentOptionsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<LookupOptionDto>> GetGroupOptionsAsync(CancellationToken ct = default);
}

public interface IPaymentService
{
    Task<PagedResult<PaymentListItemDto>> GetPagedAsync(
        string? search,
        int? subscriptionId,
        PaymentMethod? method,
        PaymentStatus? status,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default);

    Task<ServiceResult<PaymentRecordDto>> PrepareRecordAsync(int subscriptionId, int? installmentId = null, CancellationToken ct = default);
    Task<ServiceResult<int>> RecordPaymentAsync(PaymentRecordDto dto, CancellationToken ct = default);
    Task<ServiceResult> RefundPaymentAsync(PaymentRefundDto dto, CancellationToken ct = default);
    Task<IReadOnlyList<LookupOptionDto>> GetPayableSubscriptionOptionsAsync(CancellationToken ct = default);
}

public interface IExpenseService
{
    Task<PagedResult<ExpenseListItemDto>> GetPagedAsync(
        string? search,
        string? category,
        DateTime? fromDateCairo,
        DateTime? toDateCairo,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default);

    Task<ServiceResult<ExpenseFormDto>> GetForEditAsync(int id, CancellationToken ct = default);
    Task<ServiceResult<int>> CreateAsync(ExpenseFormDto dto, CancellationToken ct = default);
    Task<ServiceResult> UpdateAsync(ExpenseFormDto dto, CancellationToken ct = default);
    Task<ServiceResult> DeleteAsync(int id, CancellationToken ct = default);
    Task<ServiceResult<ProfitLossSummaryDto>> GetProfitLossSummaryAsync(DateTime? fromDateCairo, DateTime? toDateCairo, CancellationToken ct = default);
    Task<IReadOnlyList<string>> GetDistinctCategoriesAsync(CancellationToken ct = default);
}

public interface ITeacherPayService
{
    Task<PagedResult<TeacherPayRuleListItemDto>> GetRulesPagedAsync(
        string? search,
        int? teacherId,
        TeacherPayType? type,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default);

    Task<ServiceResult<TeacherPayRuleFormDto>> GetRuleForEditAsync(int id, CancellationToken ct = default);
    Task<ServiceResult<int>> CreateRuleAsync(TeacherPayRuleFormDto dto, CancellationToken ct = default);
    Task<ServiceResult> UpdateRuleAsync(TeacherPayRuleFormDto dto, CancellationToken ct = default);
    Task<ServiceResult> DeleteRuleAsync(int id, CancellationToken ct = default);
    Task<ServiceResult<TeacherPayoutReportDto>> GetPayoutReportAsync(DateTime? fromDateCairo, DateTime? toDateCairo, int? teacherId = null, CancellationToken ct = default);
    Task<IReadOnlyList<LookupOptionDto>> GetTeacherOptionsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<LookupOptionDto>> GetGroupOptionsAsync(CancellationToken ct = default);
}
