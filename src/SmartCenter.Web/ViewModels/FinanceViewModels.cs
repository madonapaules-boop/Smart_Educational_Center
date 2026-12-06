using System.ComponentModel.DataAnnotations;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;
using SmartCenter.DAL.Enums;

namespace SmartCenter.Web.ViewModels;

// ═══════════ HANDOFF ═══════════════════════════════════════════════════════
// Task:        T2.5 | Owner: Finance Core | Status: IN-PROGRESS
// What exists: ViewModels for Plans, Subscriptions (with discounts,
//              scholarships, installments, overdue), Payments (record, refund),
//              Expenses & Profit/Loss summary, and TeacherPayRules & Payouts.
// ═══════════════════════════════════════════════════════════════════════════

public class PlansIndexViewModel
{
    public PagedResult<SubscriptionPlanListItemDto> Results { get; set; } = new();
    public string? Search { get; set; }
    public PlanBillingMode? BillingMode { get; set; }
    public bool? IsActive { get; set; }
}

public class PlanFormViewModel
{
    public int Id { get; set; }

    [Required]
    [StringLength(150)]
    public string Name { get; set; } = string.Empty;

    [Required]
    public PlanBillingMode BillingMode { get; set; } = PlanBillingMode.Monthly;

    [Range(0.01, 1000000)]
    public decimal Amount { get; set; }

    public bool IsActive { get; set; } = true;
}

public class SubscriptionsIndexViewModel
{
    public PagedResult<SubscriptionListItemDto> Results { get; set; } = new();
    public string? Search { get; set; }
    public int? StudentId { get; set; }
    public int? GroupId { get; set; }
    public SubscriptionStatus? Status { get; set; }
    public bool CanCreateOrEdit { get; set; }
    public bool CanRecordPayments { get; set; }
    public IReadOnlyList<LookupOptionDto> GroupOptions { get; set; } = Array.Empty<LookupOptionDto>();
}

public class SubscriptionFormViewModel
{
    public int Id { get; set; }

    [Required]
    [Range(1, int.MaxValue)]
    public int StudentId { get; set; }

    [Required]
    [Range(1, int.MaxValue)]
    public int GroupId { get; set; }

    [Required]
    [Range(1, int.MaxValue)]
    public int PlanId { get; set; }

    public DiscountType? DiscountType { get; set; }

    [Range(0, 1000000)]
    public decimal? DiscountValue { get; set; }

    public DiscountType? ScholarshipType { get; set; }

    [Range(0, 1000000)]
    public decimal? ScholarshipValue { get; set; }

    public string RowVersionBase64 { get; set; } = string.Empty;
    public IReadOnlyList<LookupOptionDto> StudentOptions { get; set; } = Array.Empty<LookupOptionDto>();
    public IReadOnlyList<LookupOptionDto> GroupOptions { get; set; } = Array.Empty<LookupOptionDto>();
    public IReadOnlyList<LookupOptionDto> PlanOptions { get; set; } = Array.Empty<LookupOptionDto>();
}

public class InstallmentGenerateViewModel
{
    [Required]
    public int SubscriptionId { get; set; }

    [Range(1, 24)]
    public int Count { get; set; } = 3;

    [Required]
    [DataType(DataType.Date)]
    public DateTime FirstDueDateCairo { get; set; }

    [Range(1, 365)]
    public int IntervalDays { get; set; } = 30;

    public string RowVersionBase64 { get; set; } = string.Empty;
}

public class SubscriptionDetailsViewModel
{
    public SubscriptionDetailDto Subscription { get; set; } = new();
    public InstallmentGenerateViewModel GenerateInstallments { get; set; } = new();
    public bool IsAdmin { get; set; }
    public bool CanRecordPayments { get; set; }
}

public class OverdueIndexViewModel
{
    public PagedResult<OverdueSubscriptionDto> Results { get; set; } = new();
    public string? Search { get; set; }
}

public class PaymentsIndexViewModel
{
    public PagedResult<PaymentListItemDto> Results { get; set; } = new();
    public string? Search { get; set; }
    public int? SubscriptionId { get; set; }
    public PaymentMethod? Method { get; set; }
    public PaymentStatus? Status { get; set; }
    public bool CanRecordPayments { get; set; }
    public bool CanRefund { get; set; }
}

public class PaymentRecordViewModel
{
    [Required]
    [Range(1, int.MaxValue)]
    public int SubscriptionId { get; set; }

    public int? InstallmentId { get; set; }

    [Required]
    [Range(0.01, 1000000)]
    public decimal Amount { get; set; }

    [Required]
    public PaymentMethod Method { get; set; } = PaymentMethod.Cash;

    [StringLength(500)]
    public string? Notes { get; set; }

    public string SubscriptionRowVersionBase64 { get; set; } = string.Empty;
    public IReadOnlyList<LookupOptionDto> PayableSubscriptions { get; set; } = Array.Empty<LookupOptionDto>();
    public SubscriptionDetailDto? SelectedSubscription { get; set; }
}

public class ExpensesIndexViewModel
{
    public PagedResult<ExpenseListItemDto> Results { get; set; } = new();
    public string? Search { get; set; }
    public string? Category { get; set; }
    public DateTime? FromDateCairo { get; set; }
    public DateTime? ToDateCairo { get; set; }
    public IReadOnlyList<string> CategoryOptions { get; set; } = Array.Empty<string>();
}

public class ExpenseFormViewModel
{
    public int Id { get; set; }

    [Required]
    [StringLength(120)]
    public string Category { get; set; } = string.Empty;

    [Required]
    [Range(0.01, 10000000)]
    public decimal Amount { get; set; }

    [Required]
    [DataType(DataType.Date)]
    public DateTime DateCairo { get; set; }

    [StringLength(500)]
    public string? Notes { get; set; }
}

public class ProfitLossViewModel
{
    public DateTime FromDateCairo { get; set; }
    public DateTime ToDateCairo { get; set; }
    public ProfitLossSummaryDto Summary { get; set; } = null!;
}

public class TeacherPayRulesIndexViewModel
{
    public PagedResult<TeacherPayRuleListItemDto> Results { get; set; } = new();
    public string? Search { get; set; }
    public int? TeacherId { get; set; }
    public TeacherPayType? Type { get; set; }
    public IReadOnlyList<LookupOptionDto> TeacherOptions { get; set; } = Array.Empty<LookupOptionDto>();
}

public class TeacherPayRuleFormViewModel
{
    public int Id { get; set; }

    [Required]
    [Range(1, int.MaxValue)]
    public int TeacherId { get; set; }

    public int? GroupId { get; set; }

    [Required]
    public TeacherPayType Type { get; set; } = TeacherPayType.Percentage;

    [Required]
    [Range(0.01, 1000000)]
    public decimal Value { get; set; }

    public IReadOnlyList<LookupOptionDto> TeacherOptions { get; set; } = Array.Empty<LookupOptionDto>();
    public IReadOnlyList<LookupOptionDto> GroupOptions { get; set; } = Array.Empty<LookupOptionDto>();
}

public class TeacherPayoutReportViewModel
{
    public DateTime FromDateCairo { get; set; }
    public DateTime ToDateCairo { get; set; }
    public int? TeacherId { get; set; }
    public IReadOnlyList<LookupOptionDto> TeacherOptions { get; set; } = Array.Empty<LookupOptionDto>();
    public TeacherPayoutReportDto Report { get; set; } = null!;
}
