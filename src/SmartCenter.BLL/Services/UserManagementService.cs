using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;
using SmartCenter.BLL.Interfaces;
using SmartCenter.DAL.Data;
using SmartCenter.DAL.Entities;
using SmartCenter.DAL.Enums;

namespace SmartCenter.BLL.Services;

// ═══════════ HANDOFF ═══════════════════════════════════════════════════════
// Task:        T2.1 | Owner: Foundation | Status: DONE
// What exists: Admin user management: paginated listing, activate/deactivate,
//              soft delete & restore (users + students), and assistant permissions.
// ═══════════════════════════════════════════════════════════════════════════
public class UserManagementService : IUserManagementService
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IAuditService _audit;
    private readonly ICurrentUserService _currentUser;

    public UserManagementService(
        ApplicationDbContext db,
        UserManager<ApplicationUser> userManager,
        IAuditService audit,
        ICurrentUserService currentUser)
    {
        _db = db;
        _userManager = userManager;
        _audit = audit;
        _currentUser = currentUser;
    }

    public async Task<PagedResult<UserListItemDto>> GetUsersAsync(
        string? search,
        string? roleFilter,
        bool includeDeleted,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default)
    {
        var (page, size) = PagedResult<UserListItemDto>.Normalize(pageNumber, pageSize);

        var query = from u in _db.Users.AsNoTracking()
                    join ur in _db.UserRoles.AsNoTracking() on u.Id equals ur.UserId into urj
                    from ur in urj.DefaultIfEmpty()
                    join r in _db.Roles.AsNoTracking() on ur.RoleId equals r.Id into rj
                    from r in rj.DefaultIfEmpty()
                    join a in _db.Assistants.AsNoTracking() on u.Id equals a.UserId into aj
                    from a in aj.DefaultIfEmpty()
                    select new
                    {
                        u.Id,
                        u.FullName,
                        Email = u.Email ?? string.Empty,
                        RoleName = r != null ? (r.Name ?? string.Empty) : string.Empty,
                        u.IsActive,
                        u.IsDeleted,
                        u.CreatedAt,
                        AssistantId = a != null ? (int?)a.Id : null,
                        CanTakeAttendance = a != null && a.CanTakeAttendance,
                        CanRecordPayments = a != null && a.CanRecordPayments,
                        CanViewStudents = a != null && a.CanViewStudents,
                        CanManageSchedule = a != null && a.CanManageSchedule,
                        CanViewReports = a != null && a.CanViewReports
                    };

        if (!includeDeleted)
        {
            query = query.Where(x => !x.IsDeleted);
        }

        if (!string.IsNullOrWhiteSpace(roleFilter))
        {
            query = query.Where(x => x.RoleName == roleFilter);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x => x.FullName.Contains(term) || x.Email.Contains(term));
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(x => x.CreatedAt)
            .Skip((page - 1) * size)
            .Take(size)
            .Select(x => new UserListItemDto(
                x.Id,
                x.FullName,
                x.Email,
                x.RoleName,
                x.IsActive,
                x.IsDeleted,
                x.CreatedAt,
                x.AssistantId,
                x.CanTakeAttendance,
                x.CanRecordPayments,
                x.CanViewStudents,
                x.CanManageSchedule,
                x.CanViewReports))
            .ToListAsync(ct);

        return new PagedResult<UserListItemDto>
        {
            Items = items,
            PageNumber = page,
            PageSize = size,
            TotalCount = total
        };
    }

    public async Task<ServiceResult> SetActiveAsync(string userId, bool isActive, CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(nameof(RoleName.Admin)))
            return ServiceResult.Forbidden();

        var user = await _userManager.FindByIdAsync(userId);
        if (user == null)
            return ServiceResult.NotFound("User not found.");

        if (!isActive && user.Id == _currentUser.UserId)
            return ServiceResult.Validation("You cannot deactivate your own admin account.");

        var oldActive = user.IsActive;
        user.IsActive = isActive;

        await using var tx = await TransactionHelper.BeginIfRelationalAsync(_db, ct);
        var update = await _userManager.UpdateAsync(user);
        if (!update.Succeeded)
            return ServiceResult.Validation(string.Join("; ", update.Errors.Select(e => e.Description)));

        _audit.Stage(isActive ? "UserActivated" : "UserDeactivated", nameof(ApplicationUser), user.Id,
            new { IsActive = oldActive }, new { IsActive = isActive });

        await _db.SaveChangesAsync(ct);
        if (tx != null) await tx.CommitAsync(ct);
        return ServiceResult.Success();
    }

    public async Task<ServiceResult> SoftDeleteAsync(string userId, CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(nameof(RoleName.Admin)))
            return ServiceResult.Forbidden();

        var user = await _db.Users
            .Include(u => u.StudentProfile)
            .Include(u => u.TeacherProfile)
            .FirstOrDefaultAsync(u => u.Id == userId, ct);

        if (user == null)
            return ServiceResult.NotFound("User not found.");

        if (user.Id == _currentUser.UserId)
            return ServiceResult.Validation("You cannot delete your own admin account.");

        if (user.IsDeleted)
            return ServiceResult.Validation("User is already deleted.");

        var now = DateTime.UtcNow;
        user.IsDeleted = true;
        user.DeletedAt = now;
        user.IsActive = false;

        if (user.StudentProfile != null)
        {
            user.StudentProfile.IsDeleted = true;
            user.StudentProfile.DeletedAt = now;
        }

        if (user.TeacherProfile != null)
        {
            user.TeacherProfile.IsDeleted = true;
            user.TeacherProfile.IsActive = false;
        }

        _audit.Stage("SoftDeleted", nameof(ApplicationUser), user.Id,
            new { IsDeleted = false }, new { IsDeleted = true, DeletedAt = now });

        await _db.SaveChangesAsync(ct);
        return ServiceResult.Success();
    }

    public async Task<ServiceResult> RestoreAsync(string userId, CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(nameof(RoleName.Admin)))
            return ServiceResult.Forbidden();

        var user = await _db.Users
            .Include(u => u.StudentProfile)
            .Include(u => u.TeacherProfile)
            .FirstOrDefaultAsync(u => u.Id == userId, ct);

        if (user == null)
            return ServiceResult.NotFound("User not found.");

        if (!user.IsDeleted)
            return ServiceResult.Validation("User is not deleted.");

        user.IsDeleted = false;
        user.DeletedAt = null;
        user.IsActive = true;

        if (user.StudentProfile != null)
        {
            user.StudentProfile.IsDeleted = false;
            user.StudentProfile.DeletedAt = null;
        }

        if (user.TeacherProfile != null)
        {
            user.TeacherProfile.IsDeleted = false;
            user.TeacherProfile.IsActive = true;
        }

        _audit.Stage("Restored", nameof(ApplicationUser), user.Id,
            new { IsDeleted = true }, new { IsDeleted = false });

        await _db.SaveChangesAsync(ct);
        return ServiceResult.Success();
    }

    public async Task<ServiceResult<AssistantPermissionUpdateDto>> GetAssistantPermissionsAsync(string userId, CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(nameof(RoleName.Admin)))
            return ServiceResult<AssistantPermissionUpdateDto>.Forbidden();

        var assistant = await _db.Assistants.AsNoTracking()
            .FirstOrDefaultAsync(a => a.UserId == userId, ct);

        if (assistant == null)
            return ServiceResult<AssistantPermissionUpdateDto>.NotFound("Assistant profile not found.");

        return ServiceResult<AssistantPermissionUpdateDto>.Success(new AssistantPermissionUpdateDto
        {
            UserId = userId,
            CanTakeAttendance = assistant.CanTakeAttendance,
            CanRecordPayments = assistant.CanRecordPayments,
            CanViewStudents = assistant.CanViewStudents,
            CanManageSchedule = assistant.CanManageSchedule,
            CanViewReports = assistant.CanViewReports
        });
    }

    public async Task<ServiceResult> UpdateAssistantPermissionsAsync(AssistantPermissionUpdateDto dto, CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(nameof(RoleName.Admin)))
            return ServiceResult.Forbidden();

        var assistant = await _db.Assistants.FirstOrDefaultAsync(a => a.UserId == dto.UserId, ct);
        if (assistant == null)
            return ServiceResult.NotFound("Assistant profile not found.");

        var oldPerms = new
        {
            assistant.CanTakeAttendance,
            assistant.CanRecordPayments,
            assistant.CanViewStudents,
            assistant.CanManageSchedule,
            assistant.CanViewReports
        };

        assistant.CanTakeAttendance = dto.CanTakeAttendance;
        assistant.CanRecordPayments = dto.CanRecordPayments;
        assistant.CanViewStudents = dto.CanViewStudents;
        assistant.CanManageSchedule = dto.CanManageSchedule;
        assistant.CanViewReports = dto.CanViewReports;

        _audit.Stage("AssistantPermissionsUpdated", nameof(Assistant), assistant.Id.ToString(), oldPerms, dto);
        await _db.SaveChangesAsync(ct);
        return ServiceResult.Success();
    }
}
