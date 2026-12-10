using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;
using SmartCenter.BLL.Interfaces;
using SmartCenter.DAL.Data;
using SmartCenter.DAL.Entities;
using SmartCenter.DAL.Enums;

namespace SmartCenter.BLL.Services;

public class AuditLogQueryService : IAuditLogQueryService
{
    private readonly ApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;

    public AuditLogQueryService(ApplicationDbContext db, ICurrentUserService currentUser)
    {
        _db = db;
        _currentUser = currentUser;
    }

    public async Task<PagedResult<AuditLogDto>> GetLogsAsync(
        string? entityName,
        string? search,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(nameof(RoleName.Admin)))
        {
            return new PagedResult<AuditLogDto>();
        }

        var (page, size) = PagedResult<AuditLogDto>.Normalize(pageNumber, pageSize);

        var query = from log in _db.AuditLogs.AsNoTracking()
                    join u in _db.Users.AsNoTracking() on log.UserId equals u.Id into uj
                    from u in uj.DefaultIfEmpty()
                    select new
                    {
                        log.Id,
                        log.UserId,
                        UserEmail = u != null ? u.Email : null,
                        log.Action,
                        log.EntityName,
                        log.EntityId,
                        log.OldValue,
                        log.NewValue,
                        log.Timestamp,
                        log.IpAddress
                    };

        if (!string.IsNullOrWhiteSpace(entityName))
        {
            query = query.Where(x => x.EntityName == entityName);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x => x.Action.Contains(term)
                                  || x.EntityName.Contains(term)
                                  || (x.UserEmail != null && x.UserEmail.Contains(term)));
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(x => x.Timestamp)
            .Skip((page - 1) * size)
            .Take(size)
            .Select(x => new AuditLogDto(
                x.Id,
                x.UserId,
                x.UserEmail,
                x.Action,
                x.EntityName,
                x.EntityId,
                x.OldValue,
                x.NewValue,
                x.Timestamp,
                x.IpAddress))
            .ToListAsync(ct);

        return new PagedResult<AuditLogDto>
        {
            Items = items,
            PageNumber = page,
            PageSize = size,
            TotalCount = total
        };
    }
}

public class ProfileService : IProfileService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ICurrentUserService _currentUser;

    public ProfileService(UserManager<ApplicationUser> userManager, ICurrentUserService currentUser)
    {
        _userManager = userManager;
        _currentUser = currentUser;
    }

    public async Task<ServiceResult<ProfileDto>> GetCurrentProfileAsync(CancellationToken ct = default)
    {
        if (!_currentUser.IsAuthenticated || string.IsNullOrEmpty(_currentUser.UserId))
            return ServiceResult<ProfileDto>.Forbidden();

        var user = await _userManager.FindByIdAsync(_currentUser.UserId);
        if (user == null)
            return ServiceResult<ProfileDto>.NotFound();

        return ServiceResult<ProfileDto>.Success(new ProfileDto
        {
            UserId = user.Id,
            FullName = user.FullName,
            Email = user.Email ?? string.Empty,
            PhoneNumber = user.PhoneNumber,
            RoleName = _currentUser.RoleName ?? string.Empty
        });
    }

    public async Task<ServiceResult> UpdateCurrentProfileAsync(string fullName, string? phoneNumber, CancellationToken ct = default)
    {
        if (!_currentUser.IsAuthenticated || string.IsNullOrEmpty(_currentUser.UserId))
            return ServiceResult.Forbidden();

        if (string.IsNullOrWhiteSpace(fullName))
            return ServiceResult.Validation("Full name is required.");

        var user = await _userManager.FindByIdAsync(_currentUser.UserId);
        if (user == null)
            return ServiceResult.NotFound();

        user.FullName = fullName.Trim();
        user.PhoneNumber = string.IsNullOrWhiteSpace(phoneNumber) ? null : phoneNumber.Trim();

        var result = await _userManager.UpdateAsync(user);
        return result.Succeeded
            ? ServiceResult.Success()
            : ServiceResult.Validation(string.Join("; ", result.Errors.Select(e => e.Description)));
    }
}
