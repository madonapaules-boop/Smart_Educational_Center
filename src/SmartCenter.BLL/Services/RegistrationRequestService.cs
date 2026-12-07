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
// What exists: Registration request submission + admin approve/reject workflow.
//              Approve creates ApplicationUser + role + profile + email reset link.
// ═══════════════════════════════════════════════════════════════════════════
public class RegistrationRequestService : IRegistrationRequestService
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IEmailSender _emailSender;
    private readonly IAuditService _audit;
    private readonly ICurrentUserService _currentUser;

    public RegistrationRequestService(
        ApplicationDbContext db,
        UserManager<ApplicationUser> userManager,
        IEmailSender emailSender,
        IAuditService audit,
        ICurrentUserService currentUser)
    {
        _db = db;
        _userManager = userManager;
        _emailSender = emailSender;
        _audit = audit;
        _currentUser = currentUser;
    }

    public async Task<PagedResult<RegistrationRequestListDto>> GetRequestsAsync(
        RegistrationStatus? status,
        string? search,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default)
    {
        var (page, size) = PagedResult<RegistrationRequestListDto>.Normalize(pageNumber, pageSize);

        var query = _db.RegistrationRequests.AsNoTracking();
        if (status.HasValue)
        {
            query = query.Where(r => r.Status == status.Value);
        }
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(r => r.FullName.Contains(term) || r.Email.Contains(term) || r.Phone.Contains(term));
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(r => r.CreatedAt)
            .Skip((page - 1) * size)
            .Take(size)
            .Select(r => new RegistrationRequestListDto(
                r.Id, r.FullName, r.Email, r.Phone, r.RequestedRole, r.Notes, r.Status, r.CreatedAt, r.ReviewedAt))
            .ToListAsync(ct);

        return new PagedResult<RegistrationRequestListDto>
        {
            Items = items,
            PageNumber = page,
            PageSize = size,
            TotalCount = total
        };
    }

    public async Task<ServiceResult> SubmitPublicRequestAsync(
        string fullName,
        string email,
        string phone,
        RoleName requestedRole,
        string? notes,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(fullName) || string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(phone))
        {
            return ServiceResult.Validation("Full name, email, and phone are required.");
        }

        var normalizedEmail = email.Trim().ToLowerInvariant();
        if (await _userManager.FindByEmailAsync(normalizedEmail) != null)
        {
            return ServiceResult.Validation("An account with this email already exists.");
        }

        var pendingExists = await _db.RegistrationRequests.AsNoTracking()
            .AnyAsync(r => r.Email == normalizedEmail && r.Status == RegistrationStatus.Pending, ct);
        if (pendingExists)
        {
            return ServiceResult.Validation("A pending registration request with this email already exists.");
        }

        _db.RegistrationRequests.Add(new RegistrationRequest
        {
            FullName = fullName.Trim(),
            Email = normalizedEmail,
            Phone = phone.Trim(),
            RequestedRole = requestedRole,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            Status = RegistrationStatus.Pending
        });

        await _db.SaveChangesAsync(ct);
        return ServiceResult.Success();
    }

    public async Task<ServiceResult<string>> ApproveAsync(
        int requestId,
        RoleName assignedRole,
        string? resetUrlTemplate,
        CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(nameof(RoleName.Admin)))
            return ServiceResult<string>.Forbidden();

        var request = await _db.RegistrationRequests.FirstOrDefaultAsync(r => r.Id == requestId, ct);
        if (request == null)
            return ServiceResult<string>.NotFound("Registration request not found.");

        if (request.Status != RegistrationStatus.Pending)
            return ServiceResult<string>.Validation("Only pending requests can be approved.");

        if (await _userManager.FindByEmailAsync(request.Email) != null)
            return ServiceResult<string>.Validation("A user with this email already exists.");

        await using var tx = await TransactionHelper.BeginIfRelationalAsync(_db, ct);

        var user = new ApplicationUser
        {
            UserName = request.Email,
            Email = request.Email,
            EmailConfirmed = true,
            FullName = request.FullName,
            PhoneNumber = request.Phone,
            IsActive = true,
            CenterId = 1
        };

        var tempPassword = $"Sc!{Guid.NewGuid():N}"[..16];
        var createResult = await _userManager.CreateAsync(user, tempPassword);
        if (!createResult.Succeeded)
        {
            return ServiceResult<string>.Validation(string.Join("; ", createResult.Errors.Select(e => e.Description)));
        }

        await _userManager.AddToRoleAsync(user, assignedRole.ToString());

        switch (assignedRole)
        {
            case RoleName.Student:
                _db.Students.Add(new Student
                {
                    UserId = user.Id,
                    FullName = request.FullName,
                    Phone = request.Phone,
                    StudentCode = $"SC-{DateTime.UtcNow:yyyy}-{Random.Shared.Next(1000, 9999)}"
                });
                break;
            case RoleName.Parent:
                _db.Parents.Add(new Parent
                {
                    UserId = user.Id,
                    FullName = request.FullName,
                    Phone = request.Phone,
                    Email = request.Email
                });
                break;
            case RoleName.Teacher:
                _db.Teachers.Add(new Teacher
                {
                    UserId = user.Id,
                    FullName = request.FullName,
                    Phone = request.Phone
                });
                break;
            case RoleName.Assistant:
                _db.Assistants.Add(new Assistant
                {
                    UserId = user.Id,
                    FullName = request.FullName,
                    Phone = request.Phone
                });
                break;
        }

        request.Status = RegistrationStatus.Approved;
        request.ReviewedBy = _currentUser.UserId;
        request.ReviewedAt = DateTime.UtcNow;

        _audit.Stage("RegistrationApproved", nameof(RegistrationRequest), request.Id.ToString(),
            new { Status = RegistrationStatus.Pending }, new { Status = RegistrationStatus.Approved, Role = assignedRole.ToString() });

        await _db.SaveChangesAsync(ct);
        if (tx != null) await tx.CommitAsync(ct);

        var token = await _userManager.GeneratePasswordResetTokenAsync(user);
        var link = string.IsNullOrWhiteSpace(resetUrlTemplate)
            ? token
            : resetUrlTemplate.Replace("{email}", Uri.EscapeDataString(user.Email!)).Replace("{token}", Uri.EscapeDataString(token));

        await _emailSender.SendAsync(
            user.Email!,
            "تمت الموافقة على طلب التسجيل - Smart Educational Center",
            $"<p>مرحباً {user.FullName}، تمت الموافقة على حسابك. يمكنك تعيين كلمة المرور عبر الرابط التالي: <a href=\"{link}\">تعيين كلمة المرور</a></p>",
            ct);

        return ServiceResult<string>.Success(user.Id);
    }

    public async Task<ServiceResult> RejectAsync(int requestId, CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(nameof(RoleName.Admin)))
            return ServiceResult.Forbidden();

        var request = await _db.RegistrationRequests.FirstOrDefaultAsync(r => r.Id == requestId, ct);
        if (request == null)
            return ServiceResult.NotFound("Registration request not found.");

        if (request.Status != RegistrationStatus.Pending)
            return ServiceResult.Validation("Only pending requests can be rejected.");

        request.Status = RegistrationStatus.Rejected;
        request.ReviewedBy = _currentUser.UserId;
        request.ReviewedAt = DateTime.UtcNow;

        _audit.Stage("RegistrationRejected", nameof(RegistrationRequest), request.Id.ToString(),
            new { Status = RegistrationStatus.Pending }, new { Status = RegistrationStatus.Rejected });

        await _db.SaveChangesAsync(ct);

        await _emailSender.SendAsync(
            request.Email,
            "تحديث طلب التسجيل - Smart Educational Center",
            $"<p>مرحباً {request.FullName}، نعتذر، لم يتم قبول طلب التسجيل الخاص بك في الوقت الحالي.</p>",
            ct);

        return ServiceResult.Success();
    }
}
