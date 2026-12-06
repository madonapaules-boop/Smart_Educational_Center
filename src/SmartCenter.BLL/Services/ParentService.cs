using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;
using SmartCenter.BLL.Interfaces;
using SmartCenter.DAL.Data;
using SmartCenter.DAL.Entities;
using SmartCenter.DAL.Enums;

namespace SmartCenter.BLL.Services;

public class ParentService : IParentService
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ICurrentUserService _currentUser;
    private readonly IAuditService _audit;

    public ParentService(
        ApplicationDbContext db,
        UserManager<ApplicationUser> userManager,
        ICurrentUserService currentUser,
        IAuditService audit)
    {
        _db = db;
        _userManager = userManager;
        _currentUser = currentUser;
        _audit = audit;
    }

    public async Task<PagedResult<ParentListItemDto>> GetPagedAsync(
        string? search,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default)
    {
        var (page, size) = PagedResult<ParentListItemDto>.Normalize(pageNumber, pageSize);

        var query = _db.Parents.AsNoTracking().AsQueryable();

        if (!_currentUser.IsInRole(nameof(RoleName.Admin)))
        {
            if (_currentUser.IsInRole(nameof(RoleName.Parent)) && _currentUser.ParentId.HasValue)
            {
                var pid = _currentUser.ParentId.Value;
                query = query.Where(p => p.Id == pid);
            }
            else
            {
                return new PagedResult<ParentListItemDto>
                {
                    Items = Array.Empty<ParentListItemDto>(),
                    PageNumber = page,
                    PageSize = size,
                    TotalCount = 0
                };
            }
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(p =>
                p.FullName.Contains(term) || p.Email.Contains(term) || p.Phone.Contains(term));
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(p => p.CreatedAt)
            .Skip((page - 1) * size)
            .Take(size)
            .Select(p => new ParentListItemDto(
                p.Id,
                p.UserId,
                p.FullName,
                p.Phone,
                p.Email,
                p.Address,
                p.User.IsActive,
                p.StudentLinks.Count(sl => !sl.Student.IsDeleted)))
            .ToListAsync(ct);

        return new PagedResult<ParentListItemDto>
        {
            Items = items,
            PageNumber = page,
            PageSize = size,
            TotalCount = total
        };
    }

    public async Task<ServiceResult<ParentDetailDto>> GetByIdAsync(int id, CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(nameof(RoleName.Admin))
            && !(_currentUser.IsInRole(nameof(RoleName.Parent)) && _currentUser.ParentId == id))
        {
            return ServiceResult<ParentDetailDto>.Forbidden();
        }

        var parent = await _db.Parents.AsNoTracking()
            .Where(p => p.Id == id)
            .Select(p => new ParentDetailDto
            {
                Id = p.Id,
                UserId = p.UserId,
                FullName = p.FullName,
                Phone = p.Phone,
                Email = p.Email,
                Address = p.Address,
                IsActive = p.User.IsActive,
                Children = p.StudentLinks
                    .Where(sl => !sl.Student.IsDeleted)
                    .Select(sl => new ParentLinkedStudentDto(
                        sl.StudentId,
                        sl.Student.FullName,
                        sl.Student.StudentCode,
                        sl.Student.GradeLevel,
                        sl.Relationship))
                    .ToList()
            })
            .FirstOrDefaultAsync(ct);

        return parent == null
            ? ServiceResult<ParentDetailDto>.NotFound("Parent not found.")
            : ServiceResult<ParentDetailDto>.Success(parent);
    }

    public async Task<ServiceResult<int>> CreateAsync(ParentCreateDto dto, CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(nameof(RoleName.Admin)))
            return ServiceResult<int>.Forbidden();

        if (string.IsNullOrWhiteSpace(dto.Phone))
            return ServiceResult<int>.Validation("Phone is required.");

        await using var tx = await TransactionHelper.BeginIfRelationalAsync(_db, ct);

        var userRes = await IdentityUserCreationHelper.CreateUserWithRoleAsync(
            _userManager, dto.FullName, dto.Email, dto.Phone, dto.Password, RoleName.Parent);

        if (!userRes.Succeeded || userRes.Data == null)
            return ServiceResult<int>.Validation(userRes.ErrorMessage ?? "Unable to create parent user.");

        var parent = new Parent
        {
            UserId = userRes.Data.Id,
            FullName = dto.FullName.Trim(),
            Phone = dto.Phone.Trim(),
            Email = userRes.Data.Email!,
            Address = string.IsNullOrWhiteSpace(dto.Address) ? null : dto.Address.Trim()
        };

        _db.Parents.Add(parent);
        await _db.SaveChangesAsync(ct);

        _audit.Stage("ParentCreated", nameof(Parent), parent.Id.ToString(), null,
            new { parent.FullName, parent.Email, parent.Phone });
        await _db.SaveChangesAsync(ct);

        if (tx != null) await tx.CommitAsync(ct);
        return ServiceResult<int>.Success(parent.Id);
    }

    public async Task<ServiceResult> UpdateAsync(ParentUpdateDto dto, CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(nameof(RoleName.Admin)))
            return ServiceResult.Forbidden();

        if (string.IsNullOrWhiteSpace(dto.FullName) || string.IsNullOrWhiteSpace(dto.Phone))
            return ServiceResult.Validation("Full name and phone are required.");

        var parent = await _db.Parents
            .Include(p => p.User)
            .FirstOrDefaultAsync(p => p.Id == dto.Id, ct);

        if (parent == null)
            return ServiceResult.NotFound("Parent not found.");

        var oldState = new { parent.FullName, parent.Phone, parent.Address };
        parent.FullName = dto.FullName.Trim();
        parent.Phone = dto.Phone.Trim();
        parent.Address = string.IsNullOrWhiteSpace(dto.Address) ? null : dto.Address.Trim();
        parent.User.FullName = parent.FullName;
        parent.User.PhoneNumber = parent.Phone;

        _audit.Stage("ParentUpdated", nameof(Parent), parent.Id.ToString(), oldState,
            new { parent.FullName, parent.Phone, parent.Address });
        await _db.SaveChangesAsync(ct);

        return ServiceResult.Success();
    }

    public async Task<ServiceResult> LinkStudentAsync(
        int parentId,
        int studentId,
        string relationship,
        CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(nameof(RoleName.Admin)))
            return ServiceResult.Forbidden();

        var parentExists = await _db.Parents.AsNoTracking().AnyAsync(p => p.Id == parentId, ct);
        if (!parentExists)
            return ServiceResult.NotFound("Parent not found.");

        var studentExists = await _db.Students.AsNoTracking().AnyAsync(s => s.Id == studentId && !s.IsDeleted, ct);
        if (!studentExists)
            return ServiceResult.NotFound("Student not found.");

        var alreadyLinked = await _db.ParentStudents.AsNoTracking()
            .AnyAsync(ps => ps.ParentId == parentId && ps.StudentId == studentId, ct);
        if (alreadyLinked)
            return ServiceResult.Validation("This student is already linked to this parent.");

        var rel = string.IsNullOrWhiteSpace(relationship) ? "Guardian" : relationship.Trim();
        _db.ParentStudents.Add(new ParentStudent
        {
            ParentId = parentId,
            StudentId = studentId,
            Relationship = rel
        });

        _audit.Stage("ParentStudentLinked", nameof(ParentStudent), $"{parentId}:{studentId}", null,
            new { ParentId = parentId, StudentId = studentId, Relationship = rel });

        await _db.SaveChangesAsync(ct);
        return ServiceResult.Success();
    }

    public async Task<ServiceResult> UnlinkStudentAsync(int parentId, int studentId, CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(nameof(RoleName.Admin)))
            return ServiceResult.Forbidden();

        var link = await _db.ParentStudents
            .FirstOrDefaultAsync(ps => ps.ParentId == parentId && ps.StudentId == studentId, ct);

        if (link == null)
            return ServiceResult.NotFound("Parent-student link not found.");

        _db.ParentStudents.Remove(link);
        _audit.Stage("ParentStudentUnlinked", nameof(ParentStudent), $"{parentId}:{studentId}",
            new { ParentId = parentId, StudentId = studentId, link.Relationship }, null);

        await _db.SaveChangesAsync(ct);
        return ServiceResult.Success();
    }
}
