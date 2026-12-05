namespace SmartCenter.DAL.Enums;

public enum PaymentMethod
{
    Cash = 1,
    Transfer = 2,
    Wallet = 3,
    Online = 4
}

public enum PaymentStatus
{
    Pending = 0,
    Completed = 1,
    Failed = 2,
    Refunded = 3
}

public enum InstallmentStatus
{
    Pending = 0,
    PartiallyPaid = 1,
    Paid = 2,
    Overdue = 3
}

public enum SubscriptionStatus
{
    Active = 1,
    Paid = 2,
    Overdue = 3,
    Cancelled = 4
}

public enum TeacherPayType
{
    Percentage = 1,
    FixedPerSession = 2,
    Monthly = 3
}

public enum PlanBillingMode
{
    Monthly = 1,
    PerTerm = 2,
    PerSession = 3
}

public enum DiscountType
{
    Percentage = 1,
    Fixed = 2
}
