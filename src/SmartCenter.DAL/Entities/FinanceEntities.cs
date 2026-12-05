using System.ComponentModel.DataAnnotations;
using SmartCenter.DAL.Enums;

namespace SmartCenter.DAL.Entities;

public class SubscriptionPlan : CenterScopedEntity
{
    public string Name { get; set; } = string.Empty;
    public PlanBillingMode BillingMode { get; set; } = PlanBillingMode.Monthly;
    public decimal Amount { get; set; }
    public bool IsActive { get; set; } = true;

    public ICollection<Subscription> Subscriptions { get; set; } = new List<Subscription>();
}

public class Subscription : CenterScopedEntity
{
    public int StudentId { get; set; }
    public int GroupId { get; set; }
    public int PlanId { get; set; }
    public DiscountType? DiscountType { get; set; }
    public decimal? DiscountValue { get; set; }
    public DiscountType? ScholarshipType { get; set; }
    public decimal? ScholarshipValue { get; set; }
    public decimal NetAmount { get; set; }
    public SubscriptionStatus Status { get; set; } = SubscriptionStatus.Active;

    [Timestamp]
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    public Student Student { get; set; } = null!;
    public Group Group { get; set; } = null!;
    public SubscriptionPlan Plan { get; set; } = null!;
    public ICollection<Installment> Installments { get; set; } = new List<Installment>();
    public ICollection<Payment> Payments { get; set; } = new List<Payment>();
}

public class Installment : CenterScopedEntity
{
    public int SubscriptionId { get; set; }
    public DateTime DueDate { get; set; }
    public decimal Amount { get; set; }
    public decimal PaidAmount { get; set; }
    public InstallmentStatus Status { get; set; } = InstallmentStatus.Pending;

    public Subscription Subscription { get; set; } = null!;
    public ICollection<Payment> Payments { get; set; } = new List<Payment>();
}

public class Payment : CenterScopedEntity
{
    public int SubscriptionId { get; set; }
    public int? InstallmentId { get; set; }
    public decimal Amount { get; set; }
    public PaymentMethod Method { get; set; } = PaymentMethod.Cash;
    public string? ProviderTransactionId { get; set; }
    public string? ReceiptNumber { get; set; }
    public PaymentStatus Status { get; set; } = PaymentStatus.Completed;
    public DateTime PaidAt { get; set; } = DateTime.UtcNow;
    public string? Notes { get; set; }

    [Timestamp]
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    public Subscription Subscription { get; set; } = null!;
    public Installment? Installment { get; set; }
}

public class Expense : CenterScopedEntity
{
    public string Category { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public DateTime Date { get; set; } = DateTime.UtcNow;
    public string? Notes { get; set; }
    public string CreatedBy { get; set; } = string.Empty;

    public ApplicationUser Creator { get; set; } = null!;
}

public class TeacherPayRule : CenterScopedEntity
{
    public int TeacherId { get; set; }
    public TeacherPayType Type { get; set; } = TeacherPayType.Percentage;
    public decimal Value { get; set; }
    public int? GroupId { get; set; }

    public Teacher Teacher { get; set; } = null!;
    public Group? Group { get; set; }
}
