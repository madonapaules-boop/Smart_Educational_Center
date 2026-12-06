using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;
using SmartCenter.BLL.Interfaces;
using SmartCenter.DAL.Data;
using SmartCenter.DAL.Entities;
using SmartCenter.DAL.Enums;

namespace SmartCenter.BLL.Services;

// ═══════════ HANDOFF ═══════════════════════════════════════════════════════
// Task:        T3.1 | Owner: Notifications/Parent/Pay | Status: DONE
// What exists: AnnouncementService supporting Center, Group, and Role broadcasts
//              with in-app Notification staging and optional post-commit email.
// ═══════════════════════════════════════════════════════════════════════════
public class AnnouncementService : IAnnouncementService
{
    private readonly ApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IOwnershipService _ownership;
    private readonly INotificationService _notifications;
    private readonly IEmailSender _emailSender;
    private readonly ILogger<AnnouncementService> _logger;

    public AnnouncementService(
        ApplicationDbContext db,
        ICurrentUserService currentUser,
        IOwnershipService ownership,
        INotificationService notifications,
        IEmailSender emailSender,
        ILogger<AnnouncementService> logger)
    {
        _db = db;
        _currentUser = currentUser;
        _ownership = ownership;
        _notifications = notifications;
        _emailSender = emailSender;
        _logger = logger;
    }

    public async Task<PagedResult<AnnouncementListItemDto>> GetPagedAsync(
        string? search,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default)
    {
        var (page, size) = PagedResult<AnnouncementListItemDto>.Normalize(pageNumber, pageSize);

        if (!_currentUser.IsAuthenticated)
            return new PagedResult<AnnouncementListItemDto> { PageNumber = page, PageSize = size };

        var query = _db.Announcements.AsNoTracking().AsQueryable();

        if (_currentUser.IsInRole(nameof(RoleName.Admin)))
        {
            // Center-wide
        }
        else if (_currentUser.IsInRole(nameof(RoleName.Teacher)) && _currentUser.TeacherId.HasValue)
        {
            var tid = _currentUser.TeacherId.Value;
            query = query.Where(a =>
                a.Audience == AnnouncementAudience.Center
                || (a.Audience == AnnouncementAudience.Role && a.RoleName == RoleName.Teacher)
                || (a.Audience == AnnouncementAudience.Group && a.Group != null && a.Group.TeacherId == tid));
        }
        else if (_currentUser.IsInRole(nameof(RoleName.Student)) && _currentUser.StudentId.HasValue)
        {
            var sid = _currentUser.StudentId.Value;
            query = query.Where(a =>
                a.Audience == AnnouncementAudience.Center
                || (a.Audience == AnnouncementAudience.Role && a.RoleName == RoleName.Student)
                || (a.Audience == AnnouncementAudience.Group && a.GroupId.HasValue
                    && _db.Enrollments.Any(e => e.StudentId == sid && e.GroupId == a.GroupId.Value && e.Status == EnrollmentStatus.Active)));
        }
        else if (_currentUser.IsInRole(nameof(RoleName.Parent)))
        {
            query = query.Where(a =>
                a.Audience == AnnouncementAudience.Center
                || (a.Audience == AnnouncementAudience.Role && a.RoleName == RoleName.Parent));
        }
        else if (_currentUser.IsInRole(nameof(RoleName.Assistant)))
        {
            query = query.Where(a =>
                a.Audience == AnnouncementAudience.Center
                || (a.Audience == AnnouncementAudience.Role && a.RoleName == RoleName.Assistant));
        }
        else
        {
            return new PagedResult<AnnouncementListItemDto> { PageNumber = page, PageSize = size };
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(a => a.Title.Contains(term) || a.Body.Contains(term));
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(a => a.CreatedAt)
            .Skip((page - 1) * size)
            .Take(size)
            .Select(a => new AnnouncementListItemDto(
                a.Id,
                a.Title,
                a.Body,
                a.Audience,
                a.GroupId,
                a.Group != null ? a.Group.Name : null,
                a.RoleName,
                a.Creator.FullName,
                a.CreatedAt))
            .ToListAsync(ct);

        return new PagedResult<AnnouncementListItemDto>
        {
            Items = items,
            PageNumber = page,
            PageSize = size,
            TotalCount = total
        };
    }

    public async Task<ServiceResult<int>> CreateAndBroadcastAsync(AnnouncementCreateDto dto, CancellationToken ct = default)
    {
        if (!_currentUser.IsAuthenticated || string.IsNullOrEmpty(_currentUser.UserId))
            return ServiceResult<int>.Forbidden();

        var isAdmin = _currentUser.IsInRole(nameof(RoleName.Admin));
        var isTeacher = _currentUser.IsInRole(nameof(RoleName.Teacher));
        if (!isAdmin && !isTeacher)
            return ServiceResult<int>.Forbidden();

        if (string.IsNullOrWhiteSpace(dto.Title) || string.IsNullOrWhiteSpace(dto.Body))
            return ServiceResult<int>.Validation("Title and body are required.");

        if (isTeacher && dto.Audience != AnnouncementAudience.Group)
            return ServiceResult<int>.Forbidden("Teachers may only post announcements to their own groups.");

        if (dto.Audience == AnnouncementAudience.Group)
        {
            if (!dto.GroupId.HasValue)
                return ServiceResult<int>.Validation("Group is required for group announcements.");

            if (!await _ownership.CanAccessGroupAsync(dto.GroupId.Value, ct))
                return ServiceResult<int>.Forbidden();
        }
        else if (dto.Audience == AnnouncementAudience.Role && !dto.RoleName.HasValue)
        {
            return ServiceResult<int>.Validation("Target role is required for role announcements.");
        }

        var announcement = new Announcement
        {
            Title = dto.Title.Trim(),
            Body = dto.Body.Trim(),
            Audience = dto.Audience,
            GroupId = dto.Audience == AnnouncementAudience.Group ? dto.GroupId : null,
            RoleName = dto.Audience == AnnouncementAudience.Role ? dto.RoleName : null,
            CreatedBy = _currentUser.UserId
        };

        List<(string UserId, string? Email)> recipients;

        if (dto.Audience == AnnouncementAudience.Center)
        {
            recipients = await _db.Users.AsNoTracking()
                .Where(u => u.IsActive && !u.IsDeleted && u.Id != _currentUser.UserId)
                .Select(u => new ValueTuple<string, string?>(u.Id, u.Email))
                .ToListAsync(ct);
        }
        else if (dto.Audience == AnnouncementAudience.Group && dto.GroupId.HasValue)
        {
            var studentRecipients = await _db.Enrollments.AsNoTracking()
                .Where(e => e.GroupId == dto.GroupId.Value && e.Status == EnrollmentStatus.Active
                         && e.Student.User.IsActive && !e.Student.IsDeleted)
                .Select(e => new ValueTuple<string, string?>(e.Student.UserId, e.Student.User.Email))
                .ToListAsync(ct);

            var parentRecipients = await _db.Enrollments.AsNoTracking()
                .Where(e => e.GroupId == dto.GroupId.Value && e.Status == EnrollmentStatus.Active)
                .SelectMany(e => e.Student.ParentLinks)
                .Where(pl => pl.Parent.User.IsActive && !pl.Parent.User.IsDeleted)
                .Select(pl => new ValueTuple<string, string?>(pl.Parent.UserId, pl.Parent.User.Email))
                .ToListAsync(ct);

            recipients = studentRecipients
                .Concat(parentRecipients)
                .GroupBy(x => x.Item1)
                .Select(g => g.First())
                .ToList();
        }
        else
        {
            var targetRole = dto.RoleName!.Value.ToString();
            recipients = await (from u in _db.Users.AsNoTracking()
                                join ur in _db.UserRoles.AsNoTracking() on u.Id equals ur.UserId
                                join r in _db.Roles.AsNoTracking() on ur.RoleId equals r.Id
                                where r.Name == targetRole && u.IsActive && !u.IsDeleted
                                select new ValueTuple<string, string?>(u.Id, u.Email))
                               .ToListAsync(ct);
        }

        await using var tx = await _db.Database.BeginTransactionAsync(ct);
        _db.Announcements.Add(announcement);

        foreach (var (uid, _) in recipients)
        {
            _notifications.StageInApp(uid, announcement.Title, announcement.Body, NotificationType.Announcement, "/Announcements");
        }

        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        if (dto.SendEmail)
        {
            foreach (var (_, email) in recipients.Where(r => !string.IsNullOrWhiteSpace(r.Email)))
            {
                try
                {
                    await _emailSender.SendAsync(email!, announcement.Title, $"<p>{System.Net.WebUtility.HtmlEncode(announcement.Body)}</p>", ct);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Announcement email dispatch failed for {Email}", email);
                }
            }
        }

        return ServiceResult<int>.Success(announcement.Id);
    }
}
