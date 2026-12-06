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
// What exists: ExpenseService (CRUD + Profit/Loss Summary, FR34) and
//              TeacherPayService (TeacherPayRule CRUD + Payout Report, FR35).
// Depends on:  T2.1 (entities, ICurrentUserService, IAuditService)
// Used by:     ExpensesController, TeacherPayRulesController (T2.5)
// ═══════════════════════════════════════════════════════════════════════════
public class ExpenseService : IExpenseService
{
    private readonly ApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IAuditService _audit;
    private readonly TimeProvider _time;

    public ExpenseService(
        ApplicationDbContext db,
        ICurrentUserService currentUser,
        IAuditService audit,
        TimeProvider? timeProvider = null)
    {
        _db = db;
        _currentUser = currentUser;
        _audit = audit;
        _time = timeProvider ?? TimeProvider.System;
    }

    public async Task<PagedResult<ExpenseListItemDto>> GetPagedAsync(
        string? search,
        string? category,
        DateTime? fromDateCairo,
        DateTime? toDateCairo,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default)
    {
        var (page, size) = PagedResult<ExpenseListItemDto>.Normalize(pageNumber, pageSize);

        if (!_currentUser.IsInRole(nameof(RoleName.Admin)))
            return new PagedResult<ExpenseListItemDto> { PageNumber = page, PageSize = size };

        var query = _db.Expenses.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(category))
        {
            var cat = category.Trim();
            query = query.Where(e => e.Category == cat);
        }

        if (fromDateCairo.HasValue)
        {
            var fromUtc = CairoTimeConverter.ToUtc(fromDateCairo.Value.Date, TimeSpan.Zero);
            query = query.Where(e => e.Date >= fromUtc);
        }

        if (toDateCairo.HasValue)
        {
            var toExclusiveUtc = CairoTimeConverter.ToUtc(toDateCairo.Value.Date.AddDays(1), TimeSpan.Zero);
            query = query.Where(e => e.Date < toExclusiveUtc);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(e =>
                e.Category.Contains(term)
                || (e.Notes != null && e.Notes.Contains(term)));
        }

        var totalCount = await query.CountAsync(ct);

        var items = await query
            .OrderByDescending(e => e.Date)
            .ThenByDescending(e => e.Id)
            .Skip((page - 1) * size)
            .Take(size)
            .Select(e => new ExpenseListItemDto(
                e.Id,
                e.Category,
                e.Amount,
                e.Date,
                e.Notes,
                e.Creator.Email ?? e.CreatedBy,
                e.CreatedAt))
            .ToListAsync(ct);

        return new PagedResult<ExpenseListItemDto>
        {
            Items = items,
            PageNumber = page,
            PageSize = size,
            TotalCount = totalCount
        };
    }

    public async Task<ServiceResult<ExpenseFormDto>> GetForEditAsync(int id, CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(nameof(RoleName.Admin)))
            return ServiceResult<ExpenseFormDto>.Forbidden();

        var row = await _db.Expenses.AsNoTracking()
            .Where(e => e.Id == id)
            .Select(e => new
            {
                e.Id,
                e.Category,
                e.Amount,
                e.Date,
                e.Notes
            })
            .FirstOrDefaultAsync(ct);

        if (row == null)
            return ServiceResult<ExpenseFormDto>.NotFound("Expense not found.");

        return ServiceResult<ExpenseFormDto>.Success(new ExpenseFormDto
        {
            Id = row.Id,
            Category = row.Category,
            Amount = row.Amount,
            DateCairo = CairoTimeConverter.ToCairo(row.Date).Date,
            Notes = row.Notes
        });
    }

    public async Task<ServiceResult<int>> CreateAsync(ExpenseFormDto dto, CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(nameof(RoleName.Admin)) || string.IsNullOrWhiteSpace(_currentUser.UserId))
            return ServiceResult<int>.Forbidden();

        var category = dto.Category?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(category))
            return ServiceResult<int>.Validation("Expense category is required.");

        if (dto.Amount <= 0m)
            return ServiceResult<int>.Validation("Expense amount must be greater than zero.");

        var expense = new Expense
        {
            Category = category,
            Amount = decimal.Round(dto.Amount, 2, MidpointRounding.AwayFromZero),
            Date = CairoTimeConverter.ToUtc(dto.DateCairo.Date, new TimeSpan(12, 0, 0)),
            Notes = string.IsNullOrWhiteSpace(dto.Notes) ? null : dto.Notes.Trim(),
            CreatedBy = _currentUser.UserId
        };

        await using var tx = await TransactionHelper.BeginIfRelationalAsync(_db, ct);
        _db.Expenses.Add(expense);
        await _db.SaveChangesAsync(ct);

        _audit.Stage("ExpenseCreated", nameof(Expense), expense.Id.ToString(), null,
            new { expense.Category, expense.Amount, expense.Date });
        await _db.SaveChangesAsync(ct);

        if (tx != null) await tx.CommitAsync(ct);
        return ServiceResult<int>.Success(expense.Id);
    }

    public async Task<ServiceResult> UpdateAsync(ExpenseFormDto dto, CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(nameof(RoleName.Admin)))
            return ServiceResult.Forbidden();

        var category = dto.Category?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(category))
            return ServiceResult.Validation("Expense category is required.");

        if (dto.Amount <= 0m)
            return ServiceResult.Validation("Expense amount must be greater than zero.");

        var expense = await _db.Expenses.FirstOrDefaultAsync(e => e.Id == dto.Id, ct);
        if (expense == null)
            return ServiceResult.NotFound("Expense not found.");

        var oldState = new { expense.Category, expense.Amount, expense.Date, expense.Notes };

        expense.Category = category;
        expense.Amount = decimal.Round(dto.Amount, 2, MidpointRounding.AwayFromZero);
        expense.Date = CairoTimeConverter.ToUtc(dto.DateCairo.Date, new TimeSpan(12, 0, 0));
        expense.Notes = string.IsNullOrWhiteSpace(dto.Notes) ? null : dto.Notes.Trim();

        await using var tx = await TransactionHelper.BeginIfRelationalAsync(_db, ct);
        _audit.Stage("ExpenseUpdated", nameof(Expense), expense.Id.ToString(), oldState,
            new { expense.Category, expense.Amount, expense.Date, expense.Notes });
        await _db.SaveChangesAsync(ct);
        if (tx != null) await tx.CommitAsync(ct);

        return ServiceResult.Success();
    }

    public async Task<ServiceResult> DeleteAsync(int id, CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(nameof(RoleName.Admin)))
            return ServiceResult.Forbidden();

        var expense = await _db.Expenses.FirstOrDefaultAsync(e => e.Id == id, ct);
        if (expense == null)
            return ServiceResult.NotFound("Expense not found.");

        var oldState = new { expense.Category, expense.Amount, expense.Date, expense.Notes };

        await using var tx = await TransactionHelper.BeginIfRelationalAsync(_db, ct);
        _db.Expenses.Remove(expense);
        _audit.Stage("ExpenseDeleted", nameof(Expense), id.ToString(), oldState, null);
        await _db.SaveChangesAsync(ct);
        if (tx != null) await tx.CommitAsync(ct);

        return ServiceResult.Success();
    }

    public async Task<ServiceResult<ProfitLossSummaryDto>> GetProfitLossSummaryAsync(
        DateTime? fromDateCairo,
        DateTime? toDateCairo,
        CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(nameof(RoleName.Admin)))
            return ServiceResult<ProfitLossSummaryDto>.Forbidden();

        var cairoToday = CairoTimeConverter.ToCairo(_time.GetUtcNow().UtcDateTime).Date;
        var fromCairo = (fromDateCairo ?? new DateTime(cairoToday.Year, cairoToday.Month, 1)).Date;
        var toCairo = (toDateCairo ?? cairoToday).Date;
        if (toCairo < fromCairo)
            (fromCairo, toCairo) = (toCairo, fromCairo);

        var fromUtc = CairoTimeConverter.ToUtc(fromCairo, TimeSpan.Zero);
        var toExclusiveUtc = CairoTimeConverter.ToUtc(toCairo.AddDays(1), TimeSpan.Zero);

        var payments = await _db.Payments.AsNoTracking()
            .Where(p => p.PaidAt >= fromUtc && p.PaidAt < toExclusiveUtc
                     && (p.Status == PaymentStatus.Completed || p.Status == PaymentStatus.Refunded))
            .Select(p => new { p.Amount, p.Method, p.Status })
            .ToListAsync(ct);

        var expenses = await _db.Expenses.AsNoTracking()
            .Where(e => e.Date >= fromUtc && e.Date < toExclusiveUtc)
            .Select(e => new { e.Category, e.Amount })
            .ToListAsync(ct);

        var currency = await _db.Centers.AsNoTracking()
            .Select(c => c.CurrencyLabel)
            .FirstOrDefaultAsync(ct) ?? "EGP";

        var completedPayments = payments.Where(p => p.Status == PaymentStatus.Completed).ToList();
        var totalRevenue = decimal.Round(completedPayments.Sum(p => p.Amount), 2, MidpointRounding.AwayFromZero);
        var totalRefunded = decimal.Round(payments.Where(p => p.Status == PaymentStatus.Refunded).Sum(p => p.Amount), 2, MidpointRounding.AwayFromZero);
        var totalExpenses = decimal.Round(expenses.Sum(e => e.Amount), 2, MidpointRounding.AwayFromZero);
        var netProfitLoss = decimal.Round(totalRevenue - totalExpenses, 2, MidpointRounding.AwayFromZero);

        var revByMethod = completedPayments
            .GroupBy(p => p.Method)
            .Select(g => new PaymentMethodBreakdownDto(
                g.Key,
                decimal.Round(g.Sum(x => x.Amount), 2, MidpointRounding.AwayFromZero),
                g.Count()))
            .OrderByDescending(x => x.TotalAmount)
            .ToList();

        var expByCategory = expenses
            .GroupBy(e => e.Category)
            .Select(g => new ExpenseCategoryBreakdownDto(
                g.Key,
                decimal.Round(g.Sum(x => x.Amount), 2, MidpointRounding.AwayFromZero),
                g.Count()))
            .OrderByDescending(x => x.TotalAmount)
            .ToList();

        return ServiceResult<ProfitLossSummaryDto>.Success(new ProfitLossSummaryDto(
            fromCairo,
            toCairo,
            currency,
            totalRevenue,
            totalRefunded,
            totalExpenses,
            netProfitLoss,
            revByMethod,
            expByCategory));
    }

    public async Task<IReadOnlyList<string>> GetDistinctCategoriesAsync(CancellationToken ct = default)
    {
        return await _db.Expenses.AsNoTracking()
            .Select(e => e.Category)
            .Distinct()
            .OrderBy(c => c)
            .ToListAsync(ct);
    }
}

public class TeacherPayService : ITeacherPayService
{
    private readonly ApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IAuditService _audit;
    private readonly TimeProvider _time;

    public TeacherPayService(
        ApplicationDbContext db,
        ICurrentUserService currentUser,
        IAuditService audit,
        TimeProvider? timeProvider = null)
    {
        _db = db;
        _currentUser = currentUser;
        _audit = audit;
        _time = timeProvider ?? TimeProvider.System;
    }

    public async Task<PagedResult<TeacherPayRuleListItemDto>> GetRulesPagedAsync(
        string? search,
        int? teacherId,
        TeacherPayType? type,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default)
    {
        var (page, size) = PagedResult<TeacherPayRuleListItemDto>.Normalize(pageNumber, pageSize);

        if (!_currentUser.IsInRole(nameof(RoleName.Admin)))
            return new PagedResult<TeacherPayRuleListItemDto> { PageNumber = page, PageSize = size };

        var query = _db.TeacherPayRules.AsNoTracking().AsQueryable();

        if (teacherId.HasValue)
            query = query.Where(r => r.TeacherId == teacherId.Value);

        if (type.HasValue)
            query = query.Where(r => r.Type == type.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(r =>
                r.Teacher.FullName.Contains(term)
                || (r.Group != null && r.Group.Name.Contains(term)));
        }

        var totalCount = await query.CountAsync(ct);

        var items = await query
            .OrderBy(r => r.Teacher.FullName)
            .ThenBy(r => r.GroupId)
            .Skip((page - 1) * size)
            .Take(size)
            .Select(r => new TeacherPayRuleListItemDto(
                r.Id,
                r.TeacherId,
                r.Teacher.FullName,
                r.GroupId,
                r.Group != null ? r.Group.Name : null,
                r.Type,
                r.Value,
                r.CreatedAt))
            .ToListAsync(ct);

        return new PagedResult<TeacherPayRuleListItemDto>
        {
            Items = items,
            PageNumber = page,
            PageSize = size,
            TotalCount = totalCount
        };
    }

    public async Task<ServiceResult<TeacherPayRuleFormDto>> GetRuleForEditAsync(int id, CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(nameof(RoleName.Admin)))
            return ServiceResult<TeacherPayRuleFormDto>.Forbidden();

        var rule = await _db.TeacherPayRules.AsNoTracking()
            .Where(r => r.Id == id)
            .Select(r => new TeacherPayRuleFormDto
            {
                Id = r.Id,
                TeacherId = r.TeacherId,
                GroupId = r.GroupId,
                Type = r.Type,
                Value = r.Value
            })
            .FirstOrDefaultAsync(ct);

        return rule == null
            ? ServiceResult<TeacherPayRuleFormDto>.NotFound("Teacher pay rule not found.")
            : ServiceResult<TeacherPayRuleFormDto>.Success(rule);
    }

    public async Task<ServiceResult<int>> CreateRuleAsync(TeacherPayRuleFormDto dto, CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(nameof(RoleName.Admin)))
            return ServiceResult<int>.Forbidden();

        var validation = await ValidateRuleAsync(dto, null, ct);
        if (!validation.Succeeded)
            return ServiceResult<int>.Validation(validation.ErrorMessage!);

        var rule = new TeacherPayRule
        {
            TeacherId = dto.TeacherId,
            GroupId = dto.GroupId,
            Type = dto.Type,
            Value = decimal.Round(dto.Value, 2, MidpointRounding.AwayFromZero)
        };

        await using var tx = await TransactionHelper.BeginIfRelationalAsync(_db, ct);
        _db.TeacherPayRules.Add(rule);
        await _db.SaveChangesAsync(ct);

        _audit.Stage("TeacherPayRuleCreated", nameof(TeacherPayRule), rule.Id.ToString(), null,
            new { rule.TeacherId, rule.GroupId, rule.Type, rule.Value });
        await _db.SaveChangesAsync(ct);

        if (tx != null) await tx.CommitAsync(ct);
        return ServiceResult<int>.Success(rule.Id);
    }

    public async Task<ServiceResult> UpdateRuleAsync(TeacherPayRuleFormDto dto, CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(nameof(RoleName.Admin)))
            return ServiceResult.Forbidden();

        var rule = await _db.TeacherPayRules.FirstOrDefaultAsync(r => r.Id == dto.Id, ct);
        if (rule == null)
            return ServiceResult.NotFound("Teacher pay rule not found.");

        var validation = await ValidateRuleAsync(dto, dto.Id, ct);
        if (!validation.Succeeded)
            return validation;

        var oldState = new { rule.TeacherId, rule.GroupId, rule.Type, rule.Value };

        rule.TeacherId = dto.TeacherId;
        rule.GroupId = dto.GroupId;
        rule.Type = dto.Type;
        rule.Value = decimal.Round(dto.Value, 2, MidpointRounding.AwayFromZero);

        await using var tx = await TransactionHelper.BeginIfRelationalAsync(_db, ct);
        _audit.Stage("TeacherPayRuleUpdated", nameof(TeacherPayRule), rule.Id.ToString(), oldState,
            new { rule.TeacherId, rule.GroupId, rule.Type, rule.Value });
        await _db.SaveChangesAsync(ct);
        if (tx != null) await tx.CommitAsync(ct);

        return ServiceResult.Success();
    }

    public async Task<ServiceResult> DeleteRuleAsync(int id, CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(nameof(RoleName.Admin)))
            return ServiceResult.Forbidden();

        var rule = await _db.TeacherPayRules.FirstOrDefaultAsync(r => r.Id == id, ct);
        if (rule == null)
            return ServiceResult.NotFound("Teacher pay rule not found.");

        var oldState = new { rule.TeacherId, rule.GroupId, rule.Type, rule.Value };

        await using var tx = await TransactionHelper.BeginIfRelationalAsync(_db, ct);
        _db.TeacherPayRules.Remove(rule);
        _audit.Stage("TeacherPayRuleDeleted", nameof(TeacherPayRule), id.ToString(), oldState, null);
        await _db.SaveChangesAsync(ct);
        if (tx != null) await tx.CommitAsync(ct);

        return ServiceResult.Success();
    }

    public async Task<ServiceResult<TeacherPayoutReportDto>> GetPayoutReportAsync(
        DateTime? fromDateCairo,
        DateTime? toDateCairo,
        int? teacherId = null,
        CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(nameof(RoleName.Admin)))
            return ServiceResult<TeacherPayoutReportDto>.Forbidden();

        var cairoToday = CairoTimeConverter.ToCairo(_time.GetUtcNow().UtcDateTime).Date;
        var fromCairo = (fromDateCairo ?? new DateTime(cairoToday.Year, cairoToday.Month, 1)).Date;
        var toCairo = (toDateCairo ?? cairoToday).Date;
        if (toCairo < fromCairo)
            (fromCairo, toCairo) = (toCairo, fromCairo);

        var fromUtc = CairoTimeConverter.ToUtc(fromCairo, TimeSpan.Zero);
        var toExclusiveUtc = CairoTimeConverter.ToUtc(toCairo.AddDays(1), TimeSpan.Zero);

        var rulesQuery = _db.TeacherPayRules.AsNoTracking().AsQueryable();
        if (teacherId.HasValue)
            rulesQuery = rulesQuery.Where(r => r.TeacherId == teacherId.Value);

        var rules = await rulesQuery
            .OrderBy(r => r.Teacher.FullName)
            .ThenBy(r => r.GroupId)
            .Select(r => new
            {
                r.Id,
                r.TeacherId,
                TeacherName = r.Teacher.FullName,
                r.GroupId,
                GroupName = r.Group != null ? r.Group.Name : null,
                r.Type,
                r.Value
            })
            .ToListAsync(ct);

        var payments = await _db.Payments.AsNoTracking()
            .Where(p => p.Status == PaymentStatus.Completed
                     && p.PaidAt >= fromUtc && p.PaidAt < toExclusiveUtc)
            .Select(p => new
            {
                p.Amount,
                p.Subscription.GroupId,
                p.Subscription.Group.TeacherId
            })
            .ToListAsync(ct);

        var heldSessions = await _db.Sessions.AsNoTracking()
            .Where(s => s.Status == SessionStatus.Held
                     && s.StartAtUtc >= fromUtc && s.StartAtUtc < toExclusiveUtc)
            .Select(s => new
            {
                s.GroupId,
                s.Group.TeacherId
            })
            .ToListAsync(ct);

        var currency = await _db.Centers.AsNoTracking()
            .Select(c => c.CurrencyLabel)
            .FirstOrDefaultAsync(ct) ?? "EGP";

        var monthsCount = Math.Max(1, ((toCairo.Year - fromCairo.Year) * 12) + toCairo.Month - fromCairo.Month + 1);

        var rows = new List<TeacherPayoutRowDto>();
        foreach (var r in rules)
        {
            var collectedRevenue = decimal.Round(
                payments
                    .Where(p => r.GroupId.HasValue ? p.GroupId == r.GroupId.Value : p.TeacherId == r.TeacherId)
                    .Sum(p => p.Amount),
                2,
                MidpointRounding.AwayFromZero);

            var sessionCount = heldSessions.Count(s =>
                r.GroupId.HasValue ? s.GroupId == r.GroupId.Value : s.TeacherId == r.TeacherId);

            var payout = r.Type switch
            {
                TeacherPayType.Percentage => decimal.Round(collectedRevenue * r.Value / 100m, 2, MidpointRounding.AwayFromZero),
                TeacherPayType.FixedPerSession => decimal.Round(sessionCount * r.Value, 2, MidpointRounding.AwayFromZero),
                TeacherPayType.Monthly => decimal.Round(monthsCount * r.Value, 2, MidpointRounding.AwayFromZero),
                _ => 0m
            };

            rows.Add(new TeacherPayoutRowDto(
                r.Id,
                r.TeacherId,
                r.TeacherName,
                r.GroupId,
                r.GroupName ?? "All Teacher Groups",
                r.Type,
                r.Value,
                collectedRevenue,
                sessionCount,
                payout));
        }

        var totalPayout = decimal.Round(rows.Sum(x => x.ComputedPayout), 2, MidpointRounding.AwayFromZero);

        return ServiceResult<TeacherPayoutReportDto>.Success(new TeacherPayoutReportDto(
            fromCairo,
            toCairo,
            currency,
            totalPayout,
            rows));
    }

    private async Task<ServiceResult> ValidateRuleAsync(TeacherPayRuleFormDto dto, int? excludeId, CancellationToken ct)
    {
        var teacherExists = await _db.Teachers.AsNoTracking().AnyAsync(t => t.Id == dto.TeacherId && !t.IsDeleted, ct);
        if (!teacherExists)
            return ServiceResult.Validation("Selected teacher does not exist.");

        if (dto.GroupId.HasValue)
        {
            var group = await _db.Groups.AsNoTracking()
                .Where(g => g.Id == dto.GroupId.Value)
                .Select(g => new { g.Id, g.TeacherId })
                .FirstOrDefaultAsync(ct);

            if (group == null)
                return ServiceResult.Validation("Selected group does not exist.");

            if (group.TeacherId != dto.TeacherId)
                return ServiceResult.Validation("Selected group is not taught by the selected teacher.");
        }

        if (dto.Value <= 0m)
            return ServiceResult.Validation("Pay rule value must be greater than zero.");

        if (dto.Type == TeacherPayType.Percentage && dto.Value > 100m)
            return ServiceResult.Validation("Percentage revenue share cannot exceed 100%.");

        var duplicate = await _db.TeacherPayRules.AsNoTracking()
            .AnyAsync(r => r.TeacherId == dto.TeacherId
                        && r.GroupId == dto.GroupId
                        && (!excludeId.HasValue || r.Id != excludeId.Value), ct);

        if (duplicate)
            return ServiceResult.Validation("A pay rule for this teacher and group scope already exists.");

        return ServiceResult.Success();
    }

    public async Task<IReadOnlyList<LookupOptionDto>> GetTeacherOptionsAsync(CancellationToken ct = default)
    {
        return await _db.Teachers.AsNoTracking()
            .Where(t => !t.IsDeleted && t.IsActive)
            .OrderBy(t => t.FullName)
            .Select(t => new LookupOptionDto(t.Id, t.FullName))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<LookupOptionDto>> GetGroupOptionsAsync(CancellationToken ct = default)
    {
        return await _db.Groups.AsNoTracking()
            .Where(g => g.IsActive)
            .OrderBy(g => g.Name)
            .Select(g => new LookupOptionDto(g.Id, $"{g.Name} ({g.Teacher.FullName})"))
            .ToListAsync(ct);
    }
}
