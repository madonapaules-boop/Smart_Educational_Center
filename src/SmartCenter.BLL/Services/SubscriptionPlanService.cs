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
// What exists: SubscriptionPlanService supporting Monthly, PerTerm, and
//              PerSession plans with Admin authorization and AuditLog tracking.
// Depends on:  T2.1 (entities, ICurrentUserService, IAuditService)
// Used by:     PlansController, SubscriptionService (T2.5)
// ═══════════════════════════════════════════════════════════════════════════
public class SubscriptionPlanService : ISubscriptionPlanService
{
    private readonly ApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IAuditService _audit;

    public SubscriptionPlanService(
        ApplicationDbContext db,
        ICurrentUserService currentUser,
        IAuditService audit)
    {
        _db = db;
        _currentUser = currentUser;
        _audit = audit;
    }

    public async Task<PagedResult<SubscriptionPlanListItemDto>> GetPagedAsync(
        string? search,
        PlanBillingMode? billingMode,
        bool? isActive,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default)
    {
        var (page, size) = PagedResult<SubscriptionPlanListItemDto>.Normalize(pageNumber, pageSize);

        if (!_currentUser.IsInRole(nameof(RoleName.Admin)))
        {
            return new PagedResult<SubscriptionPlanListItemDto> { PageNumber = page, PageSize = size };
        }

        var query = _db.SubscriptionPlans.AsNoTracking().AsQueryable();

        if (billingMode.HasValue)
            query = query.Where(p => p.BillingMode == billingMode.Value);

        if (isActive.HasValue)
            query = query.Where(p => p.IsActive == isActive.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(p => p.Name.Contains(term));
        }

        var totalCount = await query.CountAsync(ct);

        var items = await query
            .OrderByDescending(p => p.IsActive)
            .ThenBy(p => p.Name)
            .Skip((page - 1) * size)
            .Take(size)
            .Select(p => new SubscriptionPlanListItemDto(
                p.Id,
                p.Name,
                p.BillingMode,
                p.Amount,
                p.IsActive,
                p.Subscriptions.Count,
                p.CreatedAt))
            .ToListAsync(ct);

        return new PagedResult<SubscriptionPlanListItemDto>
        {
            Items = items,
            PageNumber = page,
            PageSize = size,
            TotalCount = totalCount
        };
    }

    public async Task<ServiceResult<SubscriptionPlanFormDto>> GetForEditAsync(int id, CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(nameof(RoleName.Admin)))
            return ServiceResult<SubscriptionPlanFormDto>.Forbidden();

        var plan = await _db.SubscriptionPlans.AsNoTracking()
            .Where(p => p.Id == id)
            .Select(p => new SubscriptionPlanFormDto
            {
                Id = p.Id,
                Name = p.Name,
                BillingMode = p.BillingMode,
                Amount = p.Amount,
                IsActive = p.IsActive
            })
            .FirstOrDefaultAsync(ct);

        return plan == null
            ? ServiceResult<SubscriptionPlanFormDto>.NotFound("Subscription plan not found.")
            : ServiceResult<SubscriptionPlanFormDto>.Success(plan);
    }

    public async Task<ServiceResult<int>> CreateAsync(SubscriptionPlanFormDto dto, CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(nameof(RoleName.Admin)))
            return ServiceResult<int>.Forbidden();

        var name = dto.Name?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(name))
            return ServiceResult<int>.Validation("Plan name is required.");

        if (dto.Amount <= 0m)
            return ServiceResult<int>.Validation("Plan amount must be greater than zero.");

        var plan = new SubscriptionPlan
        {
            Name = name,
            BillingMode = dto.BillingMode,
            Amount = decimal.Round(dto.Amount, 2, MidpointRounding.AwayFromZero),
            IsActive = dto.IsActive
        };

        await using var tx = await TransactionHelper.BeginIfRelationalAsync(_db, ct);
        _db.SubscriptionPlans.Add(plan);
        await _db.SaveChangesAsync(ct);

        _audit.Stage("PlanCreated", nameof(SubscriptionPlan), plan.Id.ToString(), null,
            new { plan.Name, plan.BillingMode, plan.Amount, plan.IsActive });
        await _db.SaveChangesAsync(ct);

        if (tx != null) await tx.CommitAsync(ct);
        return ServiceResult<int>.Success(plan.Id);
    }

    public async Task<ServiceResult> UpdateAsync(SubscriptionPlanFormDto dto, CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(nameof(RoleName.Admin)))
            return ServiceResult.Forbidden();

        var name = dto.Name?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(name))
            return ServiceResult.Validation("Plan name is required.");

        if (dto.Amount <= 0m)
            return ServiceResult.Validation("Plan amount must be greater than zero.");

        var plan = await _db.SubscriptionPlans.FirstOrDefaultAsync(p => p.Id == dto.Id, ct);
        if (plan == null)
            return ServiceResult.NotFound("Subscription plan not found.");

        var oldState = new { plan.Name, plan.BillingMode, plan.Amount, plan.IsActive };

        plan.Name = name;
        plan.BillingMode = dto.BillingMode;
        plan.Amount = decimal.Round(dto.Amount, 2, MidpointRounding.AwayFromZero);
        plan.IsActive = dto.IsActive;

        await using var tx = await TransactionHelper.BeginIfRelationalAsync(_db, ct);
        _audit.Stage("PlanUpdated", nameof(SubscriptionPlan), plan.Id.ToString(), oldState,
            new { plan.Name, plan.BillingMode, plan.Amount, plan.IsActive });
        await _db.SaveChangesAsync(ct);
        if (tx != null) await tx.CommitAsync(ct);

        return ServiceResult.Success();
    }

    public async Task<ServiceResult> ToggleActiveAsync(int id, CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(nameof(RoleName.Admin)))
            return ServiceResult.Forbidden();

        var plan = await _db.SubscriptionPlans.FirstOrDefaultAsync(p => p.Id == id, ct);
        if (plan == null)
            return ServiceResult.NotFound("Subscription plan not found.");

        var oldActive = plan.IsActive;
        plan.IsActive = !plan.IsActive;

        _audit.Stage("PlanStatusToggled", nameof(SubscriptionPlan), plan.Id.ToString(),
            new { IsActive = oldActive }, new { plan.IsActive });
        await _db.SaveChangesAsync(ct);

        return ServiceResult.Success();
    }

    public async Task<IReadOnlyList<LookupOptionDto>> GetActivePlanOptionsAsync(CancellationToken ct = default)
    {
        var rows = await _db.SubscriptionPlans.AsNoTracking()
            .Where(p => p.IsActive)
            .OrderBy(p => p.Name)
            .Select(p => new { p.Id, p.Name, p.BillingMode, p.Amount })
            .ToListAsync(ct);

        return rows
            .Select(p => new LookupOptionDto(p.Id, $"{p.Name} ({p.BillingMode} - {p.Amount:N2})"))
            .ToList();
    }
}
