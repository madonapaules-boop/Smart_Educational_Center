using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;
using SmartCenter.BLL.Interfaces;
using SmartCenter.DAL.Data;
using SmartCenter.DAL.Entities;
using SmartCenter.DAL.Enums;

namespace SmartCenter.BLL.Services;

// ═══════════ HANDOFF ═══════════════════════════════════════════════════════
// Task:        T3.1 | Owner: Notifications/Parent/Pay | Status: DONE
// What exists: OnlinePaymentService handling checkout intent creation and
//              HMAC-verified, idempotent webhook settlement (BR-08, BR-11).
// ═══════════════════════════════════════════════════════════════════════════
public class OnlinePaymentService : IOnlinePaymentService
{
    private readonly ApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IOwnershipService _ownership;
    private readonly IPaymentGateway _gateway;
    private readonly IAuditService _audit;
    private readonly INotificationService _notifications;
    private readonly IEmailSender _emailSender;
    private readonly ILogger<OnlinePaymentService> _logger;

    public OnlinePaymentService(
        ApplicationDbContext db,
        ICurrentUserService currentUser,
        IOwnershipService ownership,
        IPaymentGateway gateway,
        IAuditService audit,
        INotificationService notifications,
        IEmailSender emailSender,
        ILogger<OnlinePaymentService> logger)
    {
        _db = db;
        _currentUser = currentUser;
        _ownership = ownership;
        _gateway = gateway;
        _audit = audit;
        _notifications = notifications;
        _emailSender = emailSender;
        _logger = logger;
    }

    public async Task<ServiceResult<OnlineCheckoutStartResult>> InitiateOnlinePaymentAsync(
        int subscriptionId,
        int? installmentId,
        decimal amount,
        string returnBaseUrl,
        CancellationToken ct = default)
    {
        if (!await _ownership.CanAccessSubscriptionAsync(subscriptionId, ct))
            return ServiceResult<OnlineCheckoutStartResult>.Forbidden();

        var roundedAmount = decimal.Round(amount, 2, MidpointRounding.AwayFromZero);
        if (roundedAmount <= 0m)
            return ServiceResult<OnlineCheckoutStartResult>.Validation("Amount must be greater than zero.");

        var sub = await _db.Subscriptions
            .Include(s => s.Student)
            .Include(s => s.Payments)
            .Include(s => s.Installments)
            .FirstOrDefaultAsync(s => s.Id == subscriptionId, ct);

        if (sub == null)
            return ServiceResult<OnlineCheckoutStartResult>.NotFound("Subscription not found.");

        if (sub.Status == SubscriptionStatus.Cancelled)
            return ServiceResult<OnlineCheckoutStartResult>.Validation("Cannot pay a cancelled subscription.");

        var alreadyPaid = sub.Payments.Where(p => p.Status == PaymentStatus.Completed).Sum(p => p.Amount);
        var remaining = decimal.Round(sub.NetAmount - alreadyPaid, 2, MidpointRounding.AwayFromZero);
        if (roundedAmount > remaining)
            return ServiceResult<OnlineCheckoutStartResult>.Validation($"Amount exceeds remaining balance ({remaining:N2}).");

        if (installmentId.HasValue && !sub.Installments.Any(i => i.Id == installmentId.Value))
            return ServiceResult<OnlineCheckoutStartResult>.Validation("Installment does not belong to this subscription.");

        var center = await _db.Centers.AsNoTracking().FirstOrDefaultAsync(ct);
        var currency = center?.CurrencyLabel ?? "EGP";

        var intent = await _gateway.CreatePaymentIntentAsync(new PaymentIntentRequest(
            sub.Id,
            installmentId,
            roundedAmount,
            currency,
            _currentUser.Email ?? sub.Student.FullName,
            _currentUser.Email ?? "parent@smartcenter.local",
            sub.Student.Phone ?? "+201000000000",
            $"{returnBaseUrl.TrimEnd('/')}/PaymentWebhook/Return"), ct);

        if (!intent.Succeeded || string.IsNullOrWhiteSpace(intent.ProviderTransactionId) || string.IsNullOrWhiteSpace(intent.RedirectUrl))
            return ServiceResult<OnlineCheckoutStartResult>.Validation(intent.ErrorMessage ?? "Failed to initiate payment.");

        var payment = new Payment
        {
            SubscriptionId = sub.Id,
            InstallmentId = installmentId,
            Amount = roundedAmount,
            Method = PaymentMethod.Online,
            ProviderTransactionId = intent.ProviderTransactionId,
            Status = PaymentStatus.Pending,
            PaidAt = DateTime.UtcNow,
            Notes = "Online checkout initiated"
        };

        _db.Payments.Add(payment);
        await _db.SaveChangesAsync(ct);

        return ServiceResult<OnlineCheckoutStartResult>.Success(
            new OnlineCheckoutStartResult(payment.Id, intent.ProviderTransactionId, intent.RedirectUrl));
    }

    public async Task<ServiceResult<int>> ProcessWebhookAsync(
        string payload,
        string hmacHeader,
        CancellationToken ct = default)
    {
        // BR-11: Verify HMAC signature before reading or mutating any DB row
        if (!_gateway.VerifyWebhookSignature(payload, hmacHeader))
            return ServiceResult<int>.Forbidden("Invalid webhook HMAC signature.");

        var parsed = _gateway.ParseWebhook(payload);
        if (!parsed.IsValid || string.IsNullOrWhiteSpace(parsed.ProviderTransactionId))
            return ServiceResult<int>.Validation("Invalid webhook payload.");

        var payment = await _db.Payments
            .Include(p => p.Subscription)
                .ThenInclude(s => s.Student)
                    .ThenInclude(st => st.ParentLinks)
                        .ThenInclude(pl => pl.Parent)
                            .ThenInclude(pr => pr.User)
            .Include(p => p.Subscription)
                .ThenInclude(s => s.Installments)
            .Include(p => p.Subscription)
                .ThenInclude(s => s.Payments)
            .Include(p => p.Subscription)
                .ThenInclude(s => s.Group)
            .FirstOrDefaultAsync(p => p.ProviderTransactionId == parsed.ProviderTransactionId, ct);

        if (payment == null)
            return ServiceResult<int>.NotFound("Payment transaction not found.");

        // BR-11 Idempotency: replaying a completed webhook does NOT double-credit
        if (payment.Status == PaymentStatus.Completed)
            return ServiceResult<int>.Success(payment.Id);

        var now = DateTime.UtcNow;
        var emailTargets = new List<(string Email, string Name)>();

        await using var tx = await TransactionHelper.BeginIfRelationalAsync(_db, ct);

        if (parsed.IsPaid)
        {
            payment.Status = PaymentStatus.Completed;
            payment.PaidAt = now;
            payment.ReceiptNumber ??= $"REC-{now:yyyyMMdd}-{payment.Id:D6}";

            var sub = payment.Subscription;
            var toAllocate = payment.Amount;

            if (payment.InstallmentId.HasValue)
            {
                var inst = sub.Installments.FirstOrDefault(i => i.Id == payment.InstallmentId.Value);
                if (inst != null)
                {
                    var instRem = Math.Max(0m, inst.Amount - inst.PaidAmount);
                    var applied = Math.Min(toAllocate, instRem);
                    inst.PaidAmount = decimal.Round(inst.PaidAmount + applied, 2);
                    inst.Status = inst.PaidAmount >= inst.Amount ? InstallmentStatus.Paid : InstallmentStatus.PartiallyPaid;
                    toAllocate = decimal.Round(toAllocate - applied, 2);
                }
            }

            if (toAllocate > 0m)
            {
                foreach (var inst in sub.Installments.Where(i => i.PaidAmount < i.Amount).OrderBy(i => i.DueDate))
                {
                    if (toAllocate <= 0m) break;
                    var instRem = Math.Max(0m, inst.Amount - inst.PaidAmount);
                    var applied = Math.Min(toAllocate, instRem);
                    inst.PaidAmount = decimal.Round(inst.PaidAmount + applied, 2);
                    inst.Status = inst.PaidAmount >= inst.Amount ? InstallmentStatus.Paid : InstallmentStatus.PartiallyPaid;
                    toAllocate = decimal.Round(toAllocate - applied, 2);
                }
            }

            var totalPaid = sub.Payments.Where(p => p.Status == PaymentStatus.Completed).Sum(p => p.Amount);
            if (totalPaid >= sub.NetAmount)
            {
                sub.Status = SubscriptionStatus.Paid;
            }
            else if (sub.Installments.Any(i => i.PaidAmount < i.Amount && i.DueDate < now))
            {
                sub.Status = SubscriptionStatus.Overdue;
            }
            else
            {
                sub.Status = SubscriptionStatus.Active;
            }

            _audit.Stage("OnlinePaymentCompleted", nameof(Payment), payment.Id.ToString(),
                new { Status = PaymentStatus.Pending },
                new { Status = PaymentStatus.Completed, payment.Amount, payment.ReceiptNumber, payment.ProviderTransactionId });

            var title = "تم استلام الدفع الإلكتروني";
            var msg = $"تم سداد مبلغ {payment.Amount:N2} بنجاح للطالب {sub.Student.FullName} ({sub.Group.Name}). رقم الإيصال: {payment.ReceiptNumber}";
            var receiptUrl = $"/Payments/Receipt/{payment.Id}";

            _notifications.StageInApp(sub.Student.UserId, title, msg, NotificationType.Payment, receiptUrl);

            foreach (var link in sub.Student.ParentLinks)
            {
                _notifications.StageInApp(link.Parent.UserId, title, msg, NotificationType.Payment, $"/Parent/Receipts");
                if (!string.IsNullOrWhiteSpace(link.Parent.Email))
                    emailTargets.Add((link.Parent.Email, link.Parent.FullName));
            }
        }
        else
        {
            payment.Status = PaymentStatus.Failed;
            _audit.Stage("OnlinePaymentFailed", nameof(Payment), payment.Id.ToString(),
                new { Status = PaymentStatus.Pending },
                new { Status = PaymentStatus.Failed, payment.ProviderTransactionId });
        }

        await _db.SaveChangesAsync(ct);
        if (tx != null) await tx.CommitAsync(ct);

        if (parsed.IsPaid)
        {
            foreach (var (email, name) in emailTargets.DistinctBy(x => x.Email))
            {
                try
                {
                    await _emailSender.SendAsync(
                        email,
                        "إيصال الدفع الإلكتروني - Smart Educational Center",
                        $"<p>مرحباً {name}، تم تأكيد سداد مبلغ {payment.Amount:N2} بنجاح. رقم الإيصال: <strong>{payment.ReceiptNumber}</strong>.</p>",
                        ct);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed sending payment receipt email to {Email}", email);
                }
            }
        }

        return ServiceResult<int>.Success(payment.Id);
    }
}
