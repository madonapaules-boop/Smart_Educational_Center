using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;
using SmartCenter.BLL.Interfaces;
using SmartCenter.DAL.Data;
using SmartCenter.DAL.Entities;
using SmartCenter.DAL.Enums;

namespace SmartCenter.BLL.Services;

public class TeacherService : ITeacherService
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ICurrentUserService _currentUser;
    private readonly IAuditService _audit;

    public TeacherService(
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

    public async Task<PagedResult<TeacherListItemDto>> GetPagedAsync(
        string? search,
        bool? isActive,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default)
    {
        var (page, size) = PagedResult<TeacherListItemDto>.Normalize(pageNumber, pageSize);

        if (!_currentUser.IsInRole(nameof(RoleName.Admin)))
        {
            return new PagedResult<TeacherListItemDto>
            {
                Items = Array.Empty<TeacherListItemDto>(),
                PageNumber = page,
                PageSize = size,
                TotalCount = 0
            };
        }

        var query = _db.Teachers.AsNoTracking().Where(t => !t.IsDeleted);

        if (isActive.HasValue)
            query = query.Where(t => t.IsActive == isActive.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(t =>
                t.FullName.Contains(term)
                || (t.Specialization != null && t.Specialization.Contains(term))
                || (t.User.Email != null && t.User.Email.Contains(term)));
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderBy(t => t.FullName)
            .Skip((page - 1) * size)
            .Take(size)
            .Select(t => new TeacherListItemDto(
                t.Id,
                t.UserId,
                t.FullName,
                t.User.Email ?? string.Empty,
                t.Phone,
                t.Specialization,
                t.IsActive,
                t.Groups.Count(g => g.IsActive)))
            .ToListAsync(ct);

        return new PagedResult<TeacherListItemDto>
        {
            Items = items,
            PageNumber = page,
            PageSize = size,
            TotalCount = total
        };
    }

    public async Task<ServiceResult<TeacherDetailDto>> GetByIdAsync(int id, CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(nameof(RoleName.Admin))
            && !(_currentUser.IsInRole(nameof(RoleName.Teacher)) && _currentUser.TeacherId == id))
        {
            return ServiceResult<TeacherDetailDto>.Forbidden();
        }

        var teacher = await _db.Teachers.AsNoTracking()
            .Where(t => t.Id == id && !t.IsDeleted)
            .Select(t => new TeacherDetailDto
            {
                Id = t.Id,
                UserId = t.UserId,
                FullName = t.FullName,
                Email = t.User.Email ?? string.Empty,
                Phone = t.Phone,
                Specialization = t.Specialization,
                IsActive = t.IsActive,
                Groups = t.Groups.Select(g => new TeacherGroupSummaryDto(
                    g.Id,
                    g.Name,
                    g.Course.Name,
                    g.Capacity,
                    g.Enrollments.Count(e => e.Status == EnrollmentStatus.Active),
                    g.IsActive)).ToList()
            })
            .FirstOrDefaultAsync(ct);

        return teacher == null
            ? ServiceResult<TeacherDetailDto>.NotFound("Teacher not found.")
            : ServiceResult<TeacherDetailDto>.Success(teacher);
    }

    public async Task<ServiceResult<int>> CreateAsync(TeacherCreateDto dto, CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(nameof(RoleName.Admin)))
            return ServiceResult<int>.Forbidden();

        await using var tx = await TransactionHelper.BeginIfRelationalAsync(_db, ct);

        var userRes = await IdentityUserCreationHelper.CreateUserWithRoleAsync(
            _userManager, dto.FullName, dto.Email, dto.Phone, dto.Password, RoleName.Teacher);

        if (!userRes.Succeeded || userRes.Data == null)
            return ServiceResult<int>.Validation(userRes.ErrorMessage ?? "Unable to create teacher user.");

        var teacher = new Teacher
        {
            UserId = userRes.Data.Id,
            FullName = dto.FullName.Trim(),
            Phone = string.IsNullOrWhiteSpace(dto.Phone) ? null : dto.Phone.Trim(),
            Specialization = string.IsNullOrWhiteSpace(dto.Specialization) ? null : dto.Specialization.Trim(),
            IsActive = true
        };

        _db.Teachers.Add(teacher);
        await _db.SaveChangesAsync(ct);

        _audit.Stage("TeacherCreated", nameof(Teacher), teacher.Id.ToString(), null,
            new { teacher.FullName, teacher.Specialization, dto.Email });
        await _db.SaveChangesAsync(ct);

        if (tx != null) await tx.CommitAsync(ct);
        return ServiceResult<int>.Success(teacher.Id);
    }

    public async Task<ServiceResult> UpdateAsync(TeacherUpdateDto dto, CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(nameof(RoleName.Admin)))
            return ServiceResult.Forbidden();

        if (string.IsNullOrWhiteSpace(dto.FullName))
            return ServiceResult.Validation("Full name is required.");

        var teacher = await _db.Teachers
            .Include(t => t.User)
            .FirstOrDefaultAsync(t => t.Id == dto.Id && !t.IsDeleted, ct);

        if (teacher == null)
            return ServiceResult.NotFound("Teacher not found.");

        var oldState = new { teacher.FullName, teacher.Phone, teacher.Specialization, teacher.IsActive };
        teacher.FullName = dto.FullName.Trim();
        teacher.Phone = string.IsNullOrWhiteSpace(dto.Phone) ? null : dto.Phone.Trim();
        teacher.Specialization = string.IsNullOrWhiteSpace(dto.Specialization) ? null : dto.Specialization.Trim();
        teacher.IsActive = dto.IsActive;
        teacher.User.FullName = teacher.FullName;
        teacher.User.PhoneNumber = teacher.Phone;
        teacher.User.IsActive = dto.IsActive;

        _audit.Stage("TeacherUpdated", nameof(Teacher), teacher.Id.ToString(), oldState,
            new { teacher.FullName, teacher.Phone, teacher.Specialization, teacher.IsActive });

        await _db.SaveChangesAsync(ct);
        return ServiceResult.Success();
    }

    public async Task<IReadOnlyList<LookupOptionDto>> GetActiveTeacherOptionsAsync(CancellationToken ct = default)
    {
        return await _db.Teachers.AsNoTracking()
            .Where(t => t.IsActive && !t.IsDeleted)
            .OrderBy(t => t.FullName)
            .Select(t => new LookupOptionDto(
                t.Id,
                string.IsNullOrWhiteSpace(t.Specialization) ? t.FullName : $"{t.FullName} ({t.Specialization})"))
            .ToListAsync(ct);
    }
}
