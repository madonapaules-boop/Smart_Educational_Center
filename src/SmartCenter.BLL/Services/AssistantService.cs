using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;
using SmartCenter.BLL.Interfaces;
using SmartCenter.DAL.Data;
using SmartCenter.DAL.Entities;
using SmartCenter.DAL.Enums;

namespace SmartCenter.BLL.Services;

public class AssistantService : IAssistantService
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ICurrentUserService _currentUser;
    private readonly IAuditService _audit;

    public AssistantService(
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

    public async Task<PagedResult<AssistantListItemDto>> GetPagedAsync(
        string? search,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default)
    {
        var (page, size) = PagedResult<AssistantListItemDto>.Normalize(pageNumber, pageSize);

        if (!_currentUser.IsInRole(nameof(RoleName.Admin)))
        {
            return new PagedResult<AssistantListItemDto>
            {
                Items = Array.Empty<AssistantListItemDto>(),
                PageNumber = page,
                PageSize = size,
                TotalCount = 0
            };
        }

        var query = _db.Assistants.AsNoTracking().Where(a => !a.User.IsDeleted);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(a =>
                a.FullName.Contains(term) || (a.User.Email != null && a.User.Email.Contains(term)));
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderBy(a => a.FullName)
            .Skip((page - 1) * size)
            .Take(size)
            .Select(a => new AssistantListItemDto(
                a.Id,
                a.UserId,
                a.FullName,
                a.User.Email ?? string.Empty,
                a.Phone,
                a.User.IsActive,
                a.CanTakeAttendance,
                a.CanRecordPayments,
                a.CanViewStudents,
                a.CanManageSchedule,
                a.CanViewReports))
            .ToListAsync(ct);

        return new PagedResult<AssistantListItemDto>
        {
            Items = items,
            PageNumber = page,
            PageSize = size,
            TotalCount = total
        };
    }

    public async Task<ServiceResult<AssistantListItemDto>> GetByIdAsync(int id, CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(nameof(RoleName.Admin)))
            return ServiceResult<AssistantListItemDto>.Forbidden();

        var assistant = await _db.Assistants.AsNoTracking()
            .Where(a => a.Id == id)
            .Select(a => new AssistantListItemDto(
                a.Id,
                a.UserId,
                a.FullName,
                a.User.Email ?? string.Empty,
                a.Phone,
                a.User.IsActive,
                a.CanTakeAttendance,
                a.CanRecordPayments,
                a.CanViewStudents,
                a.CanManageSchedule,
                a.CanViewReports))
            .FirstOrDefaultAsync(ct);

        return assistant == null
            ? ServiceResult<AssistantListItemDto>.NotFound("Assistant not found.")
            : ServiceResult<AssistantListItemDto>.Success(assistant);
    }

    public async Task<ServiceResult<int>> CreateAsync(AssistantCreateDto dto, CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(nameof(RoleName.Admin)))
            return ServiceResult<int>.Forbidden();

        await using var tx = await TransactionHelper.BeginIfRelationalAsync(_db, ct);

        var userRes = await IdentityUserCreationHelper.CreateUserWithRoleAsync(
            _userManager, dto.FullName, dto.Email, dto.Phone, dto.Password, RoleName.Assistant);

        if (!userRes.Succeeded || userRes.Data == null)
            return ServiceResult<int>.Validation(userRes.ErrorMessage ?? "Unable to create assistant user.");

        var assistant = new Assistant
        {
            UserId = userRes.Data.Id,
            FullName = dto.FullName.Trim(),
            Phone = string.IsNullOrWhiteSpace(dto.Phone) ? null : dto.Phone.Trim(),
            CanTakeAttendance = dto.CanTakeAttendance,
            CanRecordPayments = dto.CanRecordPayments,
            CanViewStudents = dto.CanViewStudents,
            CanManageSchedule = dto.CanManageSchedule,
            CanViewReports = dto.CanViewReports
        };

        _db.Assistants.Add(assistant);
        await _db.SaveChangesAsync(ct);

        _audit.Stage("AssistantCreated", nameof(Assistant), assistant.Id.ToString(), null,
            new { assistant.FullName, dto.Email });
        await _db.SaveChangesAsync(ct);

        if (tx != null) await tx.CommitAsync(ct);
        return ServiceResult<int>.Success(assistant.Id);
    }

    public async Task<ServiceResult> UpdateAsync(AssistantUpdateDto dto, CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(nameof(RoleName.Admin)))
            return ServiceResult.Forbidden();

        if (string.IsNullOrWhiteSpace(dto.FullName))
            return ServiceResult.Validation("Full name is required.");

        var assistant = await _db.Assistants
            .Include(a => a.User)
            .FirstOrDefaultAsync(a => a.Id == dto.Id, ct);

        if (assistant == null)
            return ServiceResult.NotFound("Assistant not found.");

        var oldState = new
        {
            assistant.FullName,
            assistant.Phone,
            assistant.User.IsActive,
            assistant.CanTakeAttendance,
            assistant.CanRecordPayments,
            assistant.CanViewStudents,
            assistant.CanManageSchedule,
            assistant.CanViewReports
        };

        assistant.FullName = dto.FullName.Trim();
        assistant.Phone = string.IsNullOrWhiteSpace(dto.Phone) ? null : dto.Phone.Trim();
        assistant.User.FullName = assistant.FullName;
        assistant.User.PhoneNumber = assistant.Phone;
        assistant.User.IsActive = dto.IsActive;

        assistant.CanTakeAttendance = dto.CanTakeAttendance;
        assistant.CanRecordPayments = dto.CanRecordPayments;
        assistant.CanViewStudents = dto.CanViewStudents;
        assistant.CanManageSchedule = dto.CanManageSchedule;
        assistant.CanViewReports = dto.CanViewReports;

        _audit.Stage("AssistantUpdated", nameof(Assistant), assistant.Id.ToString(), oldState, dto);
        await _db.SaveChangesAsync(ct);

        return ServiceResult.Success();
    }
}
