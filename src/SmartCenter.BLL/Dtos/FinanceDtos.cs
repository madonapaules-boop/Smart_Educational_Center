using SmartCenter.DAL.Enums;

namespace SmartCenter.BLL.Dtos;

// ═══════════ Subscription Plans (FR29) ═══════════

public record SubscriptionPlanListItemDto(
    int Id,
    string Name,
    PlanBillingMode BillingMode,
    decimal Amount,
    bool IsActive,
    int SubscriptionCount,
    DateTime CreatedAt);

public class SubscriptionPlanFormDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public PlanBillingMode BillingMode { get; set; } = PlanBillingMode.Monthly;
    public decimal Amount { get; set; }
    public bool IsActive { get; set; } = true;
}

// ═══════════ Subscriptions & Installments (FR29, FR30, FR32) ═══════════

public record SubscriptionListItemDto(
    int Id,
    int StudentId,
    string StudentName,
    string StudentCode,
    int GroupId,
    string GroupName,
    int PlanId,
    string PlanName,
    PlanBillingMode BillingMode,
    decimal PlanAmount,
    decimal NetAmount,
    decimal PaidAmount,
    decimal RemainingAmount,
    SubscriptionStatus Status,
    int InstallmentCount,
    int OverdueInstallmentCount,
    DateTime CreatedAt);

public record InstallmentItemDto(
    int Id,
    int SubscriptionId,
    DateTime DueDate,
    decimal Amount,
    decimal PaidAmount,
    decimal RemainingAmount,
    InstallmentStatus Status);

public record SubscriptionPaymentItemDto(
    int Id,
    int SubscriptionId,
    int? InstallmentId,
    decimal Amount,
    PaymentMethod Method,
    PaymentStatus Status,
    string? ReceiptNumber,
    DateTime PaidAt,
    string? Notes,
    string RowVersionBase64);

public class SubscriptionDetailDto
{
    public int Id { get; set; }
    public int StudentId { get; set; }
    public string StudentName { get; set; } = string.Empty;
    public string StudentCode { get; set; } = string.Empty;
    public string? StudentPhone { get; set; }
    public int GroupId { get; set; }
    public string GroupName { get; set; } = string.Empty;
    public int PlanId { get; set; }
    public string PlanName { get; set; } = string.Empty;
    public PlanBillingMode BillingMode { get; set; }
    public decimal PlanAmount { get; set; }
    public DiscountType? DiscountType { get; set; }
    public decimal? DiscountValue { get; set; }
    public DiscountType? ScholarshipType { get; set; }
    public decimal? ScholarshipValue { get; set; }
    public decimal NetAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public decimal RemainingAmount { get; set; }
    public SubscriptionStatus Status { get; set; }
    public string CurrencyLabel { get; set; } = "EGP";
    public string RowVersionBase64 { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public IReadOnlyList<InstallmentItemDto> Installments { get; set; } = Array.Empty<InstallmentItemDto>();
    public IReadOnlyList<SubscriptionPaymentItemDto> Payments { get; set; } = Array.Empty<SubscriptionPaymentItemDto>();
}

public class SubscriptionFormDto
{
    public int Id { get; set; }
    public int StudentId { get; set; }
    public int GroupId { get; set; }
    public int PlanId { get; set; }
    public DiscountType? DiscountType { get; set; }
    public decimal? DiscountValue { get; set; }
    public DiscountType? ScholarshipType { get; set; }
    public decimal? ScholarshipValue { get; set; }
    public string RowVersionBase64 { get; set; } = string.Empty;
}

public class InstallmentPlanGenerateDto
{
    public int SubscriptionId { get; set; }
    public int Count { get; set; } = 3;
    public DateTime FirstDueDateCairo { get; set; }
    public int IntervalDays { get; set; } = 30;
    public string RowVersionBase64 { get; set; } = string.Empty;
}

public record OverdueSubscriptionDto(
    int SubscriptionId,
    int StudentId,
    string StudentName,
    string StudentCode,
    string? StudentPhone,
    string? ParentPhone,
    string GroupName,
    decimal NetAmount,
    decimal PaidAmount,
    decimal RemainingAmount,
    int OverdueInstallmentCount,
    DateTime? EarliestOverdueDueDate);

public record OverdueReminderBatchResultDto(
    int OverdueSubscriptionsEvaluated,
    int NotificationsStaged,
    int EmailsAttempted);

// ═══════════ Payments & Receipts (FR31, FR32) ═══════════

public record PaymentListItemDto(
    int Id,
    int SubscriptionId,
    int StudentId,
    string StudentName,
    string StudentCode,
    string GroupName,
    int? InstallmentId,
    decimal Amount,
    PaymentMethod Method,
    PaymentStatus Status,
    string? ReceiptNumber,
    DateTime PaidAt,
    string? Notes,
    string RowVersionBase64);

public class PaymentRecordDto
{
    public int SubscriptionId { get; set; }
    public int? InstallmentId { get; set; }
    public decimal Amount { get; set; }
    public PaymentMethod Method { get; set; } = PaymentMethod.Cash;
    public string? Notes { get; set; }
    public string SubscriptionRowVersionBase64 { get; set; } = string.Empty;
}

public class PaymentRefundDto
{
    public int PaymentId { get; set; }
    public string? Reason { get; set; }
    public string RowVersionBase64 { get; set; } = string.Empty;
}

// ═══════════ Expenses & Profit/Loss (FR34) ═══════════

public record ExpenseListItemDto(
    int Id,
    string Category,
    decimal Amount,
    DateTime Date,
    string? Notes,
    string CreatedByEmail,
    DateTime CreatedAt);

public class ExpenseFormDto
{
    public int Id { get; set; }
    public string Category { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public DateTime DateCairo { get; set; }
    public string? Notes { get; set; }
}

public record ExpenseCategoryBreakdownDto(
    string Category,
    decimal TotalAmount,
    int Count);

public record PaymentMethodBreakdownDto(
    PaymentMethod Method,
    decimal TotalAmount,
    int Count);

public record ProfitLossSummaryDto(
    DateTime FromDateCairo,
    DateTime ToDateCairo,
    string CurrencyLabel,
    decimal TotalRevenue,
    decimal TotalRefunded,
    decimal TotalExpenses,
    decimal NetProfitLoss,
    IReadOnlyList<PaymentMethodBreakdownDto> RevenueByMethod,
    IReadOnlyList<ExpenseCategoryBreakdownDto> ExpensesByCategory);

// ═══════════ Teacher Revenue Share & Payouts (FR35) ═══════════

public record TeacherPayRuleListItemDto(
    int Id,
    int TeacherId,
    string TeacherName,
    int? GroupId,
    string? GroupName,
    TeacherPayType Type,
    decimal Value,
    DateTime CreatedAt);

public class TeacherPayRuleFormDto
{
    public int Id { get; set; }
    public int TeacherId { get; set; }
    public int? GroupId { get; set; }
    public TeacherPayType Type { get; set; } = TeacherPayType.Percentage;
    public decimal Value { get; set; }
}

public record TeacherPayoutRowDto(
    int RuleId,
    int TeacherId,
    string TeacherName,
    int? GroupId,
    string GroupScopeLabel,
    TeacherPayType Type,
    decimal RuleValue,
    decimal CollectedRevenue,
    int HeldSessionCount,
    decimal ComputedPayout);

public record TeacherPayoutReportDto(
    DateTime FromDateCairo,
    DateTime ToDateCairo,
    string CurrencyLabel,
    decimal TotalPayout,
    IReadOnlyList<TeacherPayoutRowDto> Rows);
