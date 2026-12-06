using Microsoft.EntityFrameworkCore;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;
using SmartCenter.BLL.Interfaces;
using SmartCenter.DAL.Data;
using SmartCenter.DAL.Entities;
using SmartCenter.DAL.Enums;

namespace SmartCenter.BLL.Services;

// ═══════════ HANDOFF ═══════════════════════════════════════════════════════
// Task:        T2.5 | Owner: Finance Core | Status: IN-PROGRESS
// What exists: PaymentService implementing offline payment recording (Cash,
//              Transfer, Wallet) with overpayment guard (BR-08), RowVersion
//              concurrency (BR-10), AuditLog (BR-16), Part 4.9 notifications,
//              and Admin refunds preserving payment history (D-16).
// Depends on:  T2.1 (entities, IOwnershipService, IAuditService, INotificationService)
// Used by:     PaymentsController, IPdfService (T2.5), T3.1 (Parent & online pay)
// ═══════════════════════════════════════════════════════════════════════════
public class PaymentService : IPaymentService
{
    private readonly ApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IOwnershipService _ownership;
    private readonly IAuditService _audit;
    private readonly INotificationService _notifications;
    private readonly TimeProvider _time;

    public PaymentService(
        ApplicationDbContext db,
        ICurrentUserService currentUser,
        IOwnershipService ownership,
        IAuditService audit,
        INotificationService notifications,
        TimeProvider? timeProvider = null)
    {
        _db = db;
        _currentUser = currentUser;
        _ownership = ownership;
        _audit = audit;
        _notifications = notifications;
        _time = timeProvider ?? TimeProvider.System;
    }

    private DateTime UtcNow => _time.GetUtcNow().UtcDateTime;

    private async Task<bool> CanRecordAtDeskAsync(CancellationToken ct)
    {
        if (!_currentUser.IsAuthenticated) return false;
        if (_currentUser.IsInRole(nameof(RoleName.Admin))) return true;
        if (_currentUser.IsInRole(nameof(RoleName.Assistant)))
            return await _ownership.HasAssistantPermissionAsync("CanRecordPayments", ct);
        return false;
    }

    public async Task<PagedResult<PaymentListItemDto>> GetPagedAsync(
        string? search,
        int? subscriptionId,
        PaymentMethod? method,
        PaymentStatus? status,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default)
    {
        var (page, size) = PagedResult<PaymentListItemDto>.Normalize(pageNumber, pageSize);

        if (!_currentUser.IsAuthenticated)
            return new PagedResult<PaymentListItemDto> { PageNumber = page, PageSize = size };

        var query = _db.Payments.AsNoTracking().AsQueryable();

        if (_currentUser.IsInRole(nameof(RoleName.Admin)))
        {
            // Center-wide
        }
        else if (_currentUser.IsInRole(nameof(RoleName.Assistant)))
        {
            if (!await _ownership.HasAssistantPermissionAsync("CanRecordPayments", ct))
                return new PagedResult<PaymentListItemDto> { PageNumber = page, PageSize = size };
        }
        else if (_currentUser.IsInRole(nameof(RoleName.Student)) && _currentUser.StudentId.HasValue)
        {
            var sid = _currentUser.StudentId.Value;
            query = query.Where(p => p.Subscription.StudentId == sid);
        }
        else if (_currentUser.IsInRole(nameof(RoleName.Parent)) && _currentUser.ParentId.HasValue)
        {
            var pid = _currentUser.ParentId.Value;
            query = query.Where(p => _db.ParentStudents.Any(ps =>
                ps.ParentId == pid && ps.StudentId == p.Subscription.StudentId));
        }
        else
        {
            return new PagedResult<PaymentListItemDto> { PageNumber = page, PageSize = size };
        }

        if (subscriptionId.HasValue)
            query = query.Where(p => p.SubscriptionId == subscriptionId.Value);

        if (method.HasValue)
            query = query.Where(p => p.Method == method.Value);

        if (status.HasValue)
            query = query.Where(p => p.Status == status.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(p =>
                (p.ReceiptNumber != null && p.ReceiptNumber.Contains(term))
                || p.Subscription.Student.FullName.Contains(term)
                || p.Subscription.Student.StudentCode.Contains(term)
                || p.Subscription.Group.Name.Contains(term));
        }

        var totalCount = await query.CountAsync(ct);

        var rows = await query
            .OrderByDescending(p => p.PaidAt)
            .ThenByDescending(p => p.Id)
            .Skip((page - 1) * size)
            .Take(size)
            .Select(p => new
            {
                p.Id,
                p.SubscriptionId,
                p.Subscription.StudentId,
                StudentName = p.Subscription.Student.FullName,
                p.Subscription.Student.StudentCode,
                GroupName = p.Subscription.Group.Name,
                p.InstallmentId,
                p.Amount,
                p.Method,
                p.Status,
                p.ReceiptNumber,
                p.PaidAt,
                p.Notes,
                p.RowVersion
            })
            .ToListAsync(ct);

        var items = rows.Select(r => new PaymentListItemDto(
            r.Id,
            r.SubscriptionId,
            r.StudentId,
            r.StudentName,
            r.StudentCode,
            r.GroupName,
            r.InstallmentId,
            r.Amount,
            r.Method,
            r.Status,
            r.ReceiptNumber,
            r.PaidAt,
            r.Notes,
            Convert.ToBase64String(r.RowVersion))).ToList();

        return new PagedResult<PaymentListItemDto>
        {
            Items = items,
            PageNumber = page,
            PageSize = size,
            TotalCount = totalCount
        };
    }

    public async Task<ServiceResult<PaymentRecordDto>> PrepareRecordAsync(
        int subscriptionId,
        int? installmentId = null,
        CancellationToken ct = default)
    {
        if (!await CanRecordAtDeskAsync(ct))
            return ServiceResult<PaymentRecordDto>.Forbidden();

        var sub = await _db.Subscriptions.AsNoTracking()
            .Where(s => s.Id == subscriptionId)
            .Include(s => s.Installments)
            .Include(s => s.Payments)
            .FirstOrDefaultAsync(ct);

        if (sub == null)
            return ServiceResult<PaymentRecordDto>.NotFound("Subscription not found.");

        if (sub.Status == SubscriptionStatus.Cancelled)
            return ServiceResult<PaymentRecordDto>.Validation("Cannot record payment for a cancelled subscription.");

        var paid = sub.Payments.Where(p => p.Status == PaymentStatus.Completed).Sum(p => p.Amount);
        var remaining = decimal.Round(sub.NetAmount - paid, 2, MidpointRounding.AwayFromZero);

        if (remaining <= 0m)
            return ServiceResult<PaymentRecordDto>.Validation("Subscription is already fully paid.");

        decimal suggestedAmount = remaining;
        if (installmentId.HasValue)
        {
            var inst = sub.Installments.FirstOrDefault(i => i.Id == installmentId.Value);
            if (inst == null)
                return ServiceResult<PaymentRecordDto>.Validation("Selected installment does not belong to this subscription.");

            var instRemaining = decimal.Round(Math.Max(0m, inst.Amount - inst.PaidAmount), 2, MidpointRounding.AwayFromZero);
            suggestedAmount = Math.Min(remaining, instRemaining > 0m ? instRemaining : remaining);
        }

        return ServiceResult<PaymentRecordDto>.Success(new PaymentRecordDto
        {
            SubscriptionId = sub.Id,
            InstallmentId = installmentId,
            Amount = suggestedAmount,
            Method = PaymentMethod.Cash,
            SubscriptionRowVersionBase64 = Convert.ToBase64String(sub.RowVersion)
        });
    }

    public async Task<ServiceResult<int>> RecordPaymentAsync(PaymentRecordDto dto, CancellationToken ct = default)
    {
        if (!await CanRecordAtDeskAsync(ct))
            return ServiceResult<int>.Forbidden();

        if (dto.Method == PaymentMethod.Online)
            return ServiceResult<int>.Validation("Online payments must go through the payment gateway checkout flow.");

        var amount = decimal.Round(dto.Amount, 2, MidpointRounding.AwayFromZero);
        if (amount <= 0m)
            return ServiceResult<int>.Validation("Payment amount must be greater than zero.");

        var sub = await _db.Subscriptions
            .Include(s => s.Student)
                .ThenInclude(st => st.ParentLinks)
                    .ThenInclude(pl => pl.Parent)
            .Include(s => s.Group)
            .Include(s => s.Installments)
            .Include(s => s.Payments)
            .FirstOrDefaultAsync(s => s.Id == dto.SubscriptionId, ct);

        if (sub == null)
            return ServiceResult<int>.NotFound("Subscription not found.");

        if (sub.Status == SubscriptionStatus.Cancelled)
            return ServiceResult<int>.Validation("Cannot record a payment on a cancelled subscription.");

        if (!FinanceHelpers.TryValidateRowVersion(_db, sub, sub.RowVersion, dto.SubscriptionRowVersionBase64))
            return ServiceResult<int>.Conflict();

        var alreadyPaid = decimal.Round(
            sub.Payments.Where(p => p.Status == PaymentStatus.Completed).Sum(p => p.Amount),
            2,
            MidpointRounding.AwayFromZero);

        var remaining = decimal.Round(sub.NetAmount - alreadyPaid, 2, MidpointRounding.AwayFromZero);
        if (remaining <= 0m)
            return ServiceResult<int>.Validation("Subscription is already fully paid.");

        // BR-08: Reject overpayment
        if (amount > remaining)
            return ServiceResult<int>.Validation(
                $"Overpayment is not allowed (BR-08). Remaining balance is {remaining:N2}.");

        if (dto.InstallmentId.HasValue)
        {
            var inst = sub.Installments.FirstOrDefault(i => i.Id == dto.InstallmentId.Value);
            if (inst == null)
                return ServiceResult<int>.Validation("Selected installment does not belong to this subscription.");
            if (inst.Status == InstallmentStatus.Paid || inst.PaidAmount >= inst.Amount)
                return ServiceResult<int>.Validation("Selected installment is already paid.");
        }

        var now = UtcNow;
        var payment = new Payment
        {
            SubscriptionId = sub.Id,
            InstallmentId = dto.InstallmentId,
            Amount = amount,
            Method = dto.Method,
            ReceiptNumber = FinanceHelpers.GenerateReceiptNumber(now),
            Status = PaymentStatus.Completed,
            PaidAt = now,
            Notes = string.IsNullOrWhiteSpace(dto.Notes) ? null : dto.Notes.Trim()
        };

        await using var tx = await TransactionHelper.BeginIfRelationalAsync(_db, ct);

        sub.Payments.Add(payment);
        FinanceHelpers.RecalculateBalances(sub, now);

        try
        {
            await _db.SaveChangesAsync(ct);

            _audit.Stage("PaymentRecorded", nameof(Payment), payment.Id.ToString(), null,
                new
                {
                    payment.SubscriptionId,
                    payment.InstallmentId,
                    payment.Amount,
                    payment.Method,
                    payment.ReceiptNumber,
                    sub.Status
                });

            var title = "تم استلام دفعة مالية / Payment Receipt Ready";
            var msg = $"تم تسجيل دفعة بقيمة {payment.Amount:N2} ({payment.Method}) برقم إيصال {payment.ReceiptNumber} لـ {sub.Student.FullName} ({sub.Group.Name}).";
            var link = $"/Payments/Receipt/{payment.Id}";

            if (!string.IsNullOrWhiteSpace(sub.Student.UserId))
                _notifications.StageInApp(sub.Student.UserId, title, msg, NotificationType.Payment, link);

            foreach (var pl in sub.Student.ParentLinks)
            {
                if (!string.IsNullOrWhiteSpace(pl.Parent.UserId))
                    _notifications.StageInApp(pl.Parent.UserId, title, msg, NotificationType.Payment, link);
            }

            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return ServiceResult<int>.Conflict();
        }

        if (tx != null) await tx.CommitAsync(ct);
        return ServiceResult<int>.Success(payment.Id);
    }

    public async Task<ServiceResult> RefundPaymentAsync(PaymentRefundDto dto, CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(nameof(RoleName.Admin)))
            return ServiceResult.Forbidden();

        var payment = await _db.Payments
            .Include(p => p.Subscription)
                .ThenInclude(s => s.Student)
                    .ThenInclude(st => st.ParentLinks)
                        .ThenInclude(pl => pl.Parent)
            .Include(p => p.Subscription)
                .ThenInclude(s => s.Group)
            .Include(p => p.Subscription)
                .ThenInclude(s => s.Installments)
            .Include(p => p.Subscription)
                .ThenInclude(s => s.Payments)
            .FirstOrDefaultAsync(p => p.Id == dto.PaymentId, ct);

        if (payment == null)
            return ServiceResult.NotFound("Payment not found.");

        if (payment.Status != PaymentStatus.Completed)
            return ServiceResult.Validation("Only completed payments can be refunded.");

        if (!FinanceHelpers.TryValidateRowVersion(_db, payment, payment.RowVersion, dto.RowVersionBase64))
            return ServiceResult.Conflict();

        var oldState = new { payment.Status, payment.Amount, SubscriptionStatus = payment.Subscription.Status };

        // D-16 / BR-08: Never hard-delete payments; transition to Refunded and recalculate balances
        payment.Status = PaymentStatus.Refunded;
        if (!string.IsNullOrWhiteSpace(dto.Reason))
        {
            var reason = dto.Reason.Trim();
            payment.Notes = string.IsNullOrWhiteSpace(payment.Notes)
                ? $"Refunded: {reason}"
                : $"{payment.Notes} | Refunded: {reason}";
        }

        var now = UtcNow;
        FinanceHelpers.RecalculateBalances(payment.Subscription, now);

        await using var tx = await TransactionHelper.BeginIfRelationalAsync(_db, ct);

        _audit.Stage("PaymentRefunded", nameof(Payment), payment.Id.ToString(), oldState,
            new { payment.Status, payment.Amount, SubscriptionStatus = payment.Subscription.Status, Reason = dto.Reason });

        var title = "استرداد دفعة مالية / Payment Refunded";
        var msg = $"تم استرداد الدفعة رقم {payment.ReceiptNumber ?? payment.Id.ToString()} بقيمة {payment.Amount:N2} لاشتراك {payment.Subscription.Student.FullName}.";
        var link = $"/Subscriptions/Details/{payment.SubscriptionId}";

        if (!string.IsNullOrWhiteSpace(payment.Subscription.Student.UserId))
            _notifications.StageInApp(payment.Subscription.Student.UserId, title, msg, NotificationType.Payment, link);

        foreach (var pl in payment.Subscription.Student.ParentLinks)
        {
            if (!string.IsNullOrWhiteSpace(pl.Parent.UserId))
                _notifications.StageInApp(pl.Parent.UserId, title, msg, NotificationType.Payment, link);
        }

        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return ServiceResult.Conflict();
        }

        if (tx != null) await tx.CommitAsync(ct);
        return ServiceResult.Success();
    }

    public async Task<IReadOnlyList<LookupOptionDto>> GetPayableSubscriptionOptionsAsync(CancellationToken ct = default)
    {
        if (!await CanRecordAtDeskAsync(ct))
            return Array.Empty<LookupOptionDto>();

        var rows = await _db.Subscriptions.AsNoTracking()
            .Where(s => s.Status != SubscriptionStatus.Cancelled && s.Status != SubscriptionStatus.Paid)
            .OrderBy(s => s.Student.FullName)
            .Select(s => new
            {
                s.Id,
                StudentName = s.Student.FullName,
                s.Student.StudentCode,
                GroupName = s.Group.Name,
                s.NetAmount,
                Paid = s.Payments.Where(p => p.Status == PaymentStatus.Completed).Sum(p => (decimal?)p.Amount) ?? 0m
            })
            .ToListAsync(ct);

        return rows
            .Select(r => new { r.Id, r.StudentName, r.StudentCode, r.GroupName, Remaining = r.NetAmount - r.Paid })
            .Where(r => r.Remaining > 0m)
            .Select(r => new LookupOptionDto(r.Id, $"{r.StudentName} ({r.StudentCode}) - {r.GroupName} | {r.Remaining:N2}"))
            .ToList();
    }
}
