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
// What exists: SubscriptionService managing subscriptions, discount & scholarship
//              NetAmount rules (BR-09), RowVersion concurrency (BR-10),
//              installment schedule generation (FR30), on-request overdue
//              evaluation (BR-12), and overdue reminder triggers (Part 4.9).
// What is left:// TODO(T3.1): extend overdue reminders with HTML template formatting if needed.
// Depends on:  T2.1 (entities, IOwnershipService, IAuditService, INotificationService, IEmailSender)
// Used by:     SubscriptionsController, PaymentService (T2.5), T3.1 (Parent), T3.3 (Risk Score)
// ═══════════════════════════════════════════════════════════════════════════
public class SubscriptionService : ISubscriptionService
{
    private readonly ApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IOwnershipService _ownership;
    private readonly IAuditService _audit;
    private readonly INotificationService _notifications;
    private readonly IEmailSender _emailSender;
    private readonly TimeProvider _time;

    public SubscriptionService(
        ApplicationDbContext db,
        ICurrentUserService currentUser,
        IOwnershipService ownership,
        IAuditService audit,
        INotificationService notifications,
        IEmailSender emailSender,
        TimeProvider? timeProvider = null)
    {
        _db = db;
        _currentUser = currentUser;
        _ownership = ownership;
        _audit = audit;
        _notifications = notifications;
        _emailSender = emailSender;
        _time = timeProvider ?? TimeProvider.System;
    }

    private DateTime UtcNow => _time.GetUtcNow().UtcDateTime;

    private async Task<bool> CanAccessFinanceDeskAsync(CancellationToken ct)
    {
        if (!_currentUser.IsAuthenticated) return false;
        if (_currentUser.IsInRole(nameof(RoleName.Admin))) return true;
        if (_currentUser.IsInRole(nameof(RoleName.Assistant)))
            return await _ownership.HasAssistantPermissionAsync("CanRecordPayments", ct);
        return false;
    }

    public async Task<PagedResult<SubscriptionListItemDto>> GetPagedAsync(
        string? search,
        int? studentId,
        int? groupId,
        SubscriptionStatus? status,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default)
    {
        var (page, size) = PagedResult<SubscriptionListItemDto>.Normalize(pageNumber, pageSize);

        if (!_currentUser.IsAuthenticated)
            return new PagedResult<SubscriptionListItemDto> { PageNumber = page, PageSize = size };

        var query = _db.Subscriptions.AsNoTracking().AsQueryable();

        if (_currentUser.IsInRole(nameof(RoleName.Admin)))
        {
            // Center-wide
        }
        else if (_currentUser.IsInRole(nameof(RoleName.Assistant)))
        {
            if (!await _ownership.HasAssistantPermissionAsync("CanRecordPayments", ct))
                return new PagedResult<SubscriptionListItemDto> { PageNumber = page, PageSize = size };
        }
        else if (_currentUser.IsInRole(nameof(RoleName.Student)) && _currentUser.StudentId.HasValue)
        {
            var sid = _currentUser.StudentId.Value;
            query = query.Where(s => s.StudentId == sid);
        }
        else if (_currentUser.IsInRole(nameof(RoleName.Parent)) && _currentUser.ParentId.HasValue)
        {
            var pid = _currentUser.ParentId.Value;
            query = query.Where(s => _db.ParentStudents.Any(ps => ps.ParentId == pid && ps.StudentId == s.StudentId));
        }
        else
        {
            return new PagedResult<SubscriptionListItemDto> { PageNumber = page, PageSize = size };
        }

        if (studentId.HasValue)
            query = query.Where(s => s.StudentId == studentId.Value);

        if (groupId.HasValue)
            query = query.Where(s => s.GroupId == groupId.Value);

        if (status.HasValue)
            query = query.Where(s => s.Status == status.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(s =>
                s.Student.FullName.Contains(term)
                || s.Student.StudentCode.Contains(term)
                || s.Group.Name.Contains(term)
                || s.Plan.Name.Contains(term));
        }

        var totalCount = await query.CountAsync(ct);

        var rows = await query
            .OrderByDescending(s => s.Status == SubscriptionStatus.Overdue)
            .ThenByDescending(s => s.CreatedAt)
            .Skip((page - 1) * size)
            .Take(size)
            .Select(s => new
            {
                s.Id,
                s.StudentId,
                StudentName = s.Student.FullName,
                s.Student.StudentCode,
                s.GroupId,
                GroupName = s.Group.Name,
                s.PlanId,
                PlanName = s.Plan.Name,
                s.Plan.BillingMode,
                PlanAmount = s.Plan.Amount,
                s.NetAmount,
                PaidAmount = s.Payments.Where(p => p.Status == PaymentStatus.Completed).Sum(p => (decimal?)p.Amount) ?? 0m,
                s.Status,
                InstallmentCount = s.Installments.Count,
                OverdueInstallmentCount = s.Installments.Count(i => i.Status == InstallmentStatus.Overdue),
                s.CreatedAt
            })
            .ToListAsync(ct);

        var items = rows.Select(r => new SubscriptionListItemDto(
            r.Id,
            r.StudentId,
            r.StudentName,
            r.StudentCode,
            r.GroupId,
            r.GroupName,
            r.PlanId,
            r.PlanName,
            r.BillingMode,
            r.PlanAmount,
            r.NetAmount,
            r.PaidAmount,
            decimal.Round(r.NetAmount - r.PaidAmount, 2, MidpointRounding.AwayFromZero),
            r.Status,
            r.InstallmentCount,
            r.OverdueInstallmentCount,
            r.CreatedAt)).ToList();

        return new PagedResult<SubscriptionListItemDto>
        {
            Items = items,
            PageNumber = page,
            PageSize = size,
            TotalCount = totalCount
        };
    }

    public async Task<ServiceResult<SubscriptionDetailDto>> GetByIdAsync(int id, CancellationToken ct = default)
    {
        if (!_currentUser.IsAuthenticated)
            return ServiceResult<SubscriptionDetailDto>.Forbidden();

        var exists = await _db.Subscriptions.AsNoTracking().AnyAsync(s => s.Id == id, ct);
        if (!exists)
            return ServiceResult<SubscriptionDetailDto>.NotFound("Subscription not found.");

        if (!await _ownership.CanAccessSubscriptionAsync(id, ct))
            return ServiceResult<SubscriptionDetailDto>.Forbidden();

        var sub = await _db.Subscriptions.AsNoTracking()
            .Where(s => s.Id == id)
            .Include(s => s.Student)
            .Include(s => s.Group)
            .Include(s => s.Plan)
            .Include(s => s.Installments)
            .Include(s => s.Payments)
            .FirstOrDefaultAsync(ct);

        if (sub == null)
            return ServiceResult<SubscriptionDetailDto>.NotFound("Subscription not found.");

        var currency = await _db.Centers.AsNoTracking()
            .Select(c => c.CurrencyLabel)
            .FirstOrDefaultAsync(ct) ?? "EGP";

        var paidAmount = decimal.Round(
            sub.Payments.Where(p => p.Status == PaymentStatus.Completed).Sum(p => p.Amount),
            2,
            MidpointRounding.AwayFromZero);

        var dto = new SubscriptionDetailDto
        {
            Id = sub.Id,
            StudentId = sub.StudentId,
            StudentName = sub.Student.FullName,
            StudentCode = sub.Student.StudentCode,
            StudentPhone = sub.Student.Phone,
            GroupId = sub.GroupId,
            GroupName = sub.Group.Name,
            PlanId = sub.PlanId,
            PlanName = sub.Plan.Name,
            BillingMode = sub.Plan.BillingMode,
            PlanAmount = sub.Plan.Amount,
            DiscountType = sub.DiscountType,
            DiscountValue = sub.DiscountValue,
            ScholarshipType = sub.ScholarshipType,
            ScholarshipValue = sub.ScholarshipValue,
            NetAmount = sub.NetAmount,
            PaidAmount = paidAmount,
            RemainingAmount = decimal.Round(sub.NetAmount - paidAmount, 2, MidpointRounding.AwayFromZero),
            Status = sub.Status,
            CurrencyLabel = currency,
            RowVersionBase64 = Convert.ToBase64String(sub.RowVersion),
            CreatedAt = sub.CreatedAt,
            Installments = sub.Installments
                .OrderBy(i => i.DueDate)
                .ThenBy(i => i.Id)
                .Select(i => new InstallmentItemDto(
                    i.Id,
                    i.SubscriptionId,
                    i.DueDate,
                    i.Amount,
                    i.PaidAmount,
                    decimal.Round(Math.Max(0m, i.Amount - i.PaidAmount), 2, MidpointRounding.AwayFromZero),
                    i.Status))
                .ToList(),
            Payments = sub.Payments
                .OrderByDescending(p => p.PaidAt)
                .ThenByDescending(p => p.Id)
                .Select(p => new SubscriptionPaymentItemDto(
                    p.Id,
                    p.SubscriptionId,
                    p.InstallmentId,
                    p.Amount,
                    p.Method,
                    p.Status,
                    p.ReceiptNumber,
                    p.PaidAt,
                    p.Notes,
                    Convert.ToBase64String(p.RowVersion)))
                .ToList()
        };

        return ServiceResult<SubscriptionDetailDto>.Success(dto);
    }

    public async Task<ServiceResult<SubscriptionFormDto>> GetForEditAsync(int id, CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(nameof(RoleName.Admin)))
            return ServiceResult<SubscriptionFormDto>.Forbidden();

        var sub = await _db.Subscriptions.AsNoTracking()
            .Where(s => s.Id == id)
            .Select(s => new SubscriptionFormDto
            {
                Id = s.Id,
                StudentId = s.StudentId,
                GroupId = s.GroupId,
                PlanId = s.PlanId,
                DiscountType = s.DiscountType,
                DiscountValue = s.DiscountValue,
                ScholarshipType = s.ScholarshipType,
                ScholarshipValue = s.ScholarshipValue,
                RowVersionBase64 = Convert.ToBase64String(s.RowVersion)
            })
            .FirstOrDefaultAsync(ct);

        return sub == null
            ? ServiceResult<SubscriptionFormDto>.NotFound("Subscription not found.")
            : ServiceResult<SubscriptionFormDto>.Success(sub);
    }

    public async Task<ServiceResult<int>> CreateAsync(SubscriptionFormDto dto, CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(nameof(RoleName.Admin)))
            return ServiceResult<int>.Forbidden();

        var studentExists = await _db.Students.AsNoTracking().AnyAsync(s => s.Id == dto.StudentId && !s.IsDeleted, ct);
        if (!studentExists)
            return ServiceResult<int>.Validation("Selected student does not exist or is archived.");

        var groupExists = await _db.Groups.AsNoTracking().AnyAsync(g => g.Id == dto.GroupId, ct);
        if (!groupExists)
            return ServiceResult<int>.Validation("Selected group does not exist.");

        var plan = await _db.SubscriptionPlans.AsNoTracking().FirstOrDefaultAsync(p => p.Id == dto.PlanId && p.IsActive, ct);
        if (plan == null)
            return ServiceResult<int>.Validation("Selected subscription plan is missing or inactive.");

        var netResult = FinanceHelpers.ComputeNetAmount(
            plan.Amount,
            dto.DiscountType,
            dto.DiscountValue,
            dto.ScholarshipType,
            dto.ScholarshipValue);

        if (!netResult.Succeeded)
            return ServiceResult<int>.Validation(netResult.ErrorMessage!);

        var sub = new Subscription
        {
            StudentId = dto.StudentId,
            GroupId = dto.GroupId,
            PlanId = dto.PlanId,
            DiscountType = dto.DiscountType,
            DiscountValue = dto.DiscountType.HasValue ? decimal.Round(dto.DiscountValue ?? 0m, 2, MidpointRounding.AwayFromZero) : null,
            ScholarshipType = dto.ScholarshipType,
            ScholarshipValue = dto.ScholarshipType.HasValue ? decimal.Round(dto.ScholarshipValue ?? 0m, 2, MidpointRounding.AwayFromZero) : null,
            NetAmount = netResult.Data,
            Status = netResult.Data == 0m ? SubscriptionStatus.Paid : SubscriptionStatus.Active
        };

        await using var tx = await TransactionHelper.BeginIfRelationalAsync(_db, ct);
        _db.Subscriptions.Add(sub);
        await _db.SaveChangesAsync(ct);

        _audit.Stage("SubscriptionCreated", nameof(Subscription), sub.Id.ToString(), null,
            new { sub.StudentId, sub.GroupId, sub.PlanId, sub.NetAmount, sub.Status });
        await _db.SaveChangesAsync(ct);

        if (tx != null) await tx.CommitAsync(ct);
        return ServiceResult<int>.Success(sub.Id);
    }

    public async Task<ServiceResult> UpdateAsync(SubscriptionFormDto dto, CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(nameof(RoleName.Admin)))
            return ServiceResult.Forbidden();

        var sub = await _db.Subscriptions
            .Include(s => s.Payments)
            .Include(s => s.Installments)
            .FirstOrDefaultAsync(s => s.Id == dto.Id, ct);

        if (sub == null)
            return ServiceResult.NotFound("Subscription not found.");

        if (sub.Status == SubscriptionStatus.Cancelled)
            return ServiceResult.Validation("Cannot edit a cancelled subscription.");

        if (!FinanceHelpers.TryValidateRowVersion(_db, sub, sub.RowVersion, dto.RowVersionBase64))
            return ServiceResult.Conflict();

        var plan = await _db.SubscriptionPlans.AsNoTracking().FirstOrDefaultAsync(p => p.Id == dto.PlanId, ct);
        if (plan == null)
            return ServiceResult.Validation("Selected subscription plan not found.");

        var netResult = FinanceHelpers.ComputeNetAmount(
            plan.Amount,
            dto.DiscountType,
            dto.DiscountValue,
            dto.ScholarshipType,
            dto.ScholarshipValue);

        if (!netResult.Succeeded)
            return ServiceResult.Validation(netResult.ErrorMessage!);

        var completedPaid = decimal.Round(
            sub.Payments.Where(p => p.Status == PaymentStatus.Completed).Sum(p => p.Amount),
            2,
            MidpointRounding.AwayFromZero);

        if (netResult.Data < completedPaid)
            return ServiceResult.Validation(
                $"New net amount ({netResult.Data:N2}) cannot be less than already completed payments ({completedPaid:N2}). Issue a refund first.");

        var oldState = new
        {
            sub.PlanId,
            sub.DiscountType,
            sub.DiscountValue,
            sub.ScholarshipType,
            sub.ScholarshipValue,
            sub.NetAmount,
            sub.Status
        };

        sub.PlanId = dto.PlanId;
        sub.DiscountType = dto.DiscountType;
        sub.DiscountValue = dto.DiscountType.HasValue ? decimal.Round(dto.DiscountValue ?? 0m, 2, MidpointRounding.AwayFromZero) : null;
        sub.ScholarshipType = dto.ScholarshipType;
        sub.ScholarshipValue = dto.ScholarshipType.HasValue ? decimal.Round(dto.ScholarshipValue ?? 0m, 2, MidpointRounding.AwayFromZero) : null;
        sub.NetAmount = netResult.Data;

        FinanceHelpers.RecalculateBalances(sub, UtcNow);

        await using var tx = await TransactionHelper.BeginIfRelationalAsync(_db, ct);
        _audit.Stage("SubscriptionUpdated", nameof(Subscription), sub.Id.ToString(), oldState,
            new
            {
                sub.PlanId,
                sub.DiscountType,
                sub.DiscountValue,
                sub.ScholarshipType,
                sub.ScholarshipValue,
                sub.NetAmount,
                sub.Status
            });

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

    public async Task<ServiceResult> CancelAsync(int id, string rowVersionBase64, CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(nameof(RoleName.Admin)))
            return ServiceResult.Forbidden();

        var sub = await _db.Subscriptions.FirstOrDefaultAsync(s => s.Id == id, ct);
        if (sub == null)
            return ServiceResult.NotFound("Subscription not found.");

        if (sub.Status == SubscriptionStatus.Cancelled)
            return ServiceResult.Success();

        if (!FinanceHelpers.TryValidateRowVersion(_db, sub, sub.RowVersion, rowVersionBase64))
            return ServiceResult.Conflict();

        var oldStatus = sub.Status;
        sub.Status = SubscriptionStatus.Cancelled;

        await using var tx = await TransactionHelper.BeginIfRelationalAsync(_db, ct);
        _audit.Stage("SubscriptionCancelled", nameof(Subscription), sub.Id.ToString(),
            new { Status = oldStatus }, new { sub.Status });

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

    public async Task<ServiceResult> GenerateInstallmentsAsync(InstallmentPlanGenerateDto dto, CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(nameof(RoleName.Admin)))
            return ServiceResult.Forbidden();

        if (dto.Count < 1 || dto.Count > 24)
            return ServiceResult.Validation("Installment count must be between 1 and 24.");

        if (dto.IntervalDays < 1 || dto.IntervalDays > 365)
            return ServiceResult.Validation("Interval days must be between 1 and 365.");

        var sub = await _db.Subscriptions
            .Include(s => s.Installments)
            .Include(s => s.Payments)
            .FirstOrDefaultAsync(s => s.Id == dto.SubscriptionId, ct);

        if (sub == null)
            return ServiceResult.NotFound("Subscription not found.");

        if (sub.Status == SubscriptionStatus.Cancelled)
            return ServiceResult.Validation("Cannot generate installments for a cancelled subscription.");

        if (sub.NetAmount <= 0m)
            return ServiceResult.Validation("Cannot generate installments when net amount is zero.");

        if (!FinanceHelpers.TryValidateRowVersion(_db, sub, sub.RowVersion, dto.RowVersionBase64))
            return ServiceResult.Conflict();

        // Clear references from existing payments before replacing installment rows (Restrict FK rule)
        foreach (var p in sub.Payments.Where(p => p.InstallmentId.HasValue))
        {
            p.InstallmentId = null;
        }

        if (sub.Installments.Count > 0)
        {
            _db.Installments.RemoveRange(sub.Installments);
            sub.Installments.Clear();
        }

        var perInstallment = decimal.Round(sub.NetAmount / dto.Count, 2, MidpointRounding.ToZero);
        var remainder = decimal.Round(sub.NetAmount - (perInstallment * dto.Count), 2, MidpointRounding.AwayFromZero);

        var firstDueDateCairo = dto.FirstDueDateCairo.Date;
        for (var i = 0; i < dto.Count; i++)
        {
            var amount = i == dto.Count - 1 ? perInstallment + remainder : perInstallment;
            var dueCairo = dto.IntervalDays == 30
                ? firstDueDateCairo.AddMonths(i)
                : firstDueDateCairo.AddDays(i * dto.IntervalDays);

            sub.Installments.Add(new Installment
            {
                SubscriptionId = sub.Id,
                DueDate = CairoTimeConverter.ToUtc(dueCairo, new TimeSpan(23, 59, 0)),
                Amount = amount,
                PaidAmount = 0m,
                Status = InstallmentStatus.Pending
            });
        }

        FinanceHelpers.RecalculateBalances(sub, UtcNow);

        await using var tx = await TransactionHelper.BeginIfRelationalAsync(_db, ct);
        _audit.Stage("InstallmentsGenerated", nameof(Subscription), sub.Id.ToString(), null,
            new { dto.Count, dto.IntervalDays, sub.NetAmount });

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

    public async Task<int> EvaluateOverdueAsync(CancellationToken ct = default)
    {
        // BR-12: Evaluated on request rather than an always-on background worker
        var now = UtcNow;
        var todayCairo = CairoTimeConverter.ToCairo(now).Date;

        var candidateSubs = await _db.Subscriptions
            .Where(s => s.Status != SubscriptionStatus.Cancelled && s.Status != SubscriptionStatus.Paid)
            .Include(s => s.Installments)
            .Include(s => s.Payments)
            .ToListAsync(ct);

        var updatedCount = 0;

        foreach (var sub in candidateSubs)
        {
            var prevSubStatus = sub.Status;
            var prevInstStatuses = sub.Installments.ToDictionary(i => i.Id, i => i.Status);

            FinanceHelpers.RecalculateBalances(sub, now);

            var changed = sub.Status != prevSubStatus
                || sub.Installments.Any(i => prevInstStatuses.TryGetValue(i.Id, out var oldSt) && oldSt != i.Status)
                || sub.Installments.Any(i => i.Status != InstallmentStatus.Paid && CairoTimeConverter.ToCairo(i.DueDate).Date < todayCairo && prevInstStatuses.GetValueOrDefault(i.Id) != InstallmentStatus.Overdue);

            if (changed)
                updatedCount++;
        }

        if (_db.ChangeTracker.HasChanges())
            await _db.SaveChangesAsync(ct);

        return updatedCount;
    }

    public async Task<PagedResult<OverdueSubscriptionDto>> GetOverduePagedAsync(
        string? search,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default)
    {
        var (page, size) = PagedResult<OverdueSubscriptionDto>.Normalize(pageNumber, pageSize);

        if (!await CanAccessFinanceDeskAsync(ct))
            return new PagedResult<OverdueSubscriptionDto> { PageNumber = page, PageSize = size };

        // Evaluate overdue statuses on request (BR-12)
        await EvaluateOverdueAsync(ct);

        var query = _db.Subscriptions.AsNoTracking()
            .Where(s => s.Status == SubscriptionStatus.Overdue);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(s =>
                s.Student.FullName.Contains(term)
                || s.Student.StudentCode.Contains(term)
                || s.Group.Name.Contains(term));
        }

        var totalCount = await query.CountAsync(ct);

        var rows = await query
            .OrderBy(s => s.Installments
                .Where(i => i.Status == InstallmentStatus.Overdue)
                .Min(i => (DateTime?)i.DueDate))
            .ThenBy(s => s.Student.FullName)
            .Skip((page - 1) * size)
            .Take(size)
            .Select(s => new
            {
                s.Id,
                s.StudentId,
                StudentName = s.Student.FullName,
                s.Student.StudentCode,
                StudentPhone = s.Student.Phone,
                ParentPhone = s.Student.ParentLinks
                    .Select(pl => pl.Parent.Phone)
                    .FirstOrDefault(),
                GroupName = s.Group.Name,
                s.NetAmount,
                PaidAmount = s.Payments.Where(p => p.Status == PaymentStatus.Completed).Sum(p => (decimal?)p.Amount) ?? 0m,
                OverdueInstallmentCount = s.Installments.Count(i => i.Status == InstallmentStatus.Overdue),
                EarliestDue = s.Installments
                    .Where(i => i.Status == InstallmentStatus.Overdue)
                    .Min(i => (DateTime?)i.DueDate)
            })
            .ToListAsync(ct);

        var items = rows.Select(r => new OverdueSubscriptionDto(
            r.Id,
            r.StudentId,
            r.StudentName,
            r.StudentCode,
            r.StudentPhone,
            r.ParentPhone,
            r.GroupName,
            r.NetAmount,
            r.PaidAmount,
            decimal.Round(r.NetAmount - r.PaidAmount, 2, MidpointRounding.AwayFromZero),
            r.OverdueInstallmentCount,
            r.EarliestDue)).ToList();

        return new PagedResult<OverdueSubscriptionDto>
        {
            Items = items,
            PageNumber = page,
            PageSize = size,
            TotalCount = totalCount
        };
    }

    public async Task<ServiceResult<OverdueReminderBatchResultDto>> SendOverdueRemindersAsync(
        int? subscriptionId = null,
        CancellationToken ct = default)
    {
        if (!await CanAccessFinanceDeskAsync(ct))
            return ServiceResult<OverdueReminderBatchResultDto>.Forbidden();

        await EvaluateOverdueAsync(ct);

        var query = _db.Subscriptions.AsNoTracking()
            .Where(s => s.Status == SubscriptionStatus.Overdue);

        if (subscriptionId.HasValue)
            query = query.Where(s => s.Id == subscriptionId.Value);

        var overdueSubs = await query
            .Select(s => new
            {
                s.Id,
                s.NetAmount,
                Paid = s.Payments.Where(p => p.Status == PaymentStatus.Completed).Sum(p => (decimal?)p.Amount) ?? 0m,
                StudentName = s.Student.FullName,
                StudentUserId = s.Student.UserId,
                StudentEmail = s.Student.User.Email,
                GroupName = s.Group.Name,
                Parents = s.Student.ParentLinks.Select(pl => new { pl.Parent.UserId, pl.Parent.Email }).ToList()
            })
            .ToListAsync(ct);

        if (subscriptionId.HasValue && overdueSubs.Count == 0)
        {
            var exists = await _db.Subscriptions.AsNoTracking().AnyAsync(s => s.Id == subscriptionId.Value, ct);
            return exists
                ? ServiceResult<OverdueReminderBatchResultDto>.Validation("This subscription has no overdue balance.")
                : ServiceResult<OverdueReminderBatchResultDto>.NotFound("Subscription not found.");
        }

        var currency = await _db.Centers.AsNoTracking()
            .Select(c => c.CurrencyLabel)
            .FirstOrDefaultAsync(ct) ?? "EGP";

        var notificationsStaged = 0;
        var emailsAttempted = 0;

        foreach (var sub in overdueSubs)
        {
            var remaining = decimal.Round(sub.NetAmount - sub.Paid, 2, MidpointRounding.AwayFromZero);
            if (remaining <= 0m) continue;

            var title = "تذكير بمستحقات متأخرة / Overdue Payment Reminder";
            var msg = $"يوجد رصيد متأخر بقيمة {currency} {remaining:N2} لاشتراك الطالب {sub.StudentName} في {sub.GroupName}.";
            var link = $"/Subscriptions/Details/{sub.Id}";

            if (!string.IsNullOrWhiteSpace(sub.StudentUserId))
            {
                _notifications.StageInApp(sub.StudentUserId, title, msg, NotificationType.Overdue, link);
                notificationsStaged++;
            }

            if (!string.IsNullOrWhiteSpace(sub.StudentEmail))
            {
                await _emailSender.SendAsync(sub.StudentEmail, title, $"<p>{msg}</p>", ct);
                emailsAttempted++;
            }

            foreach (var parent in sub.Parents)
            {
                if (!string.IsNullOrWhiteSpace(parent.UserId))
                {
                    _notifications.StageInApp(parent.UserId, title, msg, NotificationType.Overdue, link);
                    notificationsStaged++;
                }

                if (!string.IsNullOrWhiteSpace(parent.Email))
                {
                    await _emailSender.SendAsync(parent.Email, title, $"<p>{msg}</p>", ct);
                    emailsAttempted++;
                }
            }
        }

        if (notificationsStaged > 0)
            await _db.SaveChangesAsync(ct);

        return ServiceResult<OverdueReminderBatchResultDto>.Success(
            new OverdueReminderBatchResultDto(overdueSubs.Count, notificationsStaged, emailsAttempted));
    }

    public async Task<IReadOnlyList<LookupOptionDto>> GetStudentOptionsAsync(CancellationToken ct = default)
    {
        return await _db.Students.AsNoTracking()
            .Where(s => !s.IsDeleted)
            .OrderBy(s => s.FullName)
            .Select(s => new LookupOptionDto(s.Id, $"{s.FullName} ({s.StudentCode})"))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<LookupOptionDto>> GetGroupOptionsAsync(CancellationToken ct = default)
    {
        return await _db.Groups.AsNoTracking()
            .Where(g => g.IsActive)
            .OrderBy(g => g.Name)
            .Select(g => new LookupOptionDto(g.Id, $"{g.Name} - {g.Course.Name}"))
            .ToListAsync(ct);
    }
}
