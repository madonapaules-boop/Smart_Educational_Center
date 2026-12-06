using Microsoft.EntityFrameworkCore;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;
using SmartCenter.BLL.Interfaces;
using SmartCenter.DAL.Data;
using SmartCenter.DAL.Entities;
using SmartCenter.DAL.Enums;

namespace SmartCenter.BLL.Services;

// ═══════════ HANDOFF ═══════════════════════════════════════════════════════
// Task:        T2.3 | Owner: Attendance, Content & Assignments | Status: DONE
// What exists: LectureService with group-scoped visibility (BR-04, BR-07),
//              file path / external video link support (D-13, BR-15), and
//              student in-app notification on lecture creation (Part 4.9).
// Depends on:  T2.1 (entities, IOwnershipService, INotificationService), T2.2 (groups)
// ═══════════════════════════════════════════════════════════════════════════
public class LectureService : ILectureService
{
    private readonly ApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IOwnershipService _ownership;
    private readonly INotificationService _notifications;

    public LectureService(
        ApplicationDbContext db,
        ICurrentUserService currentUser,
        IOwnershipService ownership,
        INotificationService notifications)
    {
        _db = db;
        _currentUser = currentUser;
        _ownership = ownership;
        _notifications = notifications;
    }

    public async Task<PagedResult<LectureListItemDto>> GetPagedAsync(
        string? search,
        int? groupId,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default)
    {
        if (!_currentUser.IsAuthenticated || _currentUser.IsInRole(nameof(RoleName.Assistant)))
        {
            return new PagedResult<LectureListItemDto>();
        }

        var (page, size) = PagedResult<LectureListItemDto>.Normalize(pageNumber, pageSize);

        var query = _db.Lectures.AsNoTracking().AsQueryable();

        if (_currentUser.IsInRole(nameof(RoleName.Teacher)) && _currentUser.TeacherId.HasValue)
        {
            var tid = _currentUser.TeacherId.Value;
            query = query.Where(l => l.Group.TeacherId == tid);
        }
        else if (_currentUser.IsInRole(nameof(RoleName.Student)) && _currentUser.StudentId.HasValue)
        {
            var sid = _currentUser.StudentId.Value;
            query = query.Where(l => l.Group.Enrollments.Any(e => e.StudentId == sid && e.Status == EnrollmentStatus.Active));
        }
        else if (_currentUser.IsInRole(nameof(RoleName.Parent)) && _currentUser.ParentId.HasValue)
        {
            var pid = _currentUser.ParentId.Value;
            query = query.Where(l => l.Group.Enrollments.Any(e =>
                e.Status == EnrollmentStatus.Active
                && _db.ParentStudents.Any(ps => ps.ParentId == pid && ps.StudentId == e.StudentId)));
        }
        else if (!_currentUser.IsInRole(nameof(RoleName.Admin)))
        {
            return new PagedResult<LectureListItemDto>();
        }

        if (groupId.HasValue)
            query = query.Where(l => l.GroupId == groupId.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(l => l.Title.Contains(term) || (l.Description != null && l.Description.Contains(term)));
        }

        var totalCount = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(l => l.CreatedAt)
            .Skip((page - 1) * size)
            .Take(size)
            .Select(l => new LectureListItemDto(
                l.Id,
                l.GroupId,
                l.Group.Name,
                l.Group.Course.Name,
                l.Title,
                l.FilePath != null && l.FilePath != "",
                l.VideoUrl != null && l.VideoUrl != "",
                l.CreatedAt))
            .ToListAsync(ct);

        return new PagedResult<LectureListItemDto>
        {
            Items = items,
            PageNumber = page,
            PageSize = size,
            TotalCount = totalCount
        };
    }

    public async Task<ServiceResult<LectureDetailDto>> GetByIdAsync(int id, CancellationToken ct = default)
    {
        if (!_currentUser.IsAuthenticated || _currentUser.IsInRole(nameof(RoleName.Assistant)))
            return ServiceResult<LectureDetailDto>.Forbidden();

        var lecture = await _db.Lectures.AsNoTracking()
            .Where(l => l.Id == id)
            .Select(l => new LectureDetailDto
            {
                Id = l.Id,
                GroupId = l.GroupId,
                GroupName = l.Group.Name,
                CourseName = l.Group.Course.Name,
                TeacherName = l.Group.Teacher.FullName,
                Title = l.Title,
                Description = l.Description,
                FilePath = l.FilePath,
                VideoUrl = l.VideoUrl,
                TextContent = l.TextContent,
                CreatedAt = l.CreatedAt,
                UpdatedAt = l.UpdatedAt
            })
            .FirstOrDefaultAsync(ct);

        if (lecture == null)
            return ServiceResult<LectureDetailDto>.NotFound("Lecture not found.");

        if (!await _ownership.CanAccessGroupAsync(lecture.GroupId, ct))
            return ServiceResult<LectureDetailDto>.Forbidden();

        return ServiceResult<LectureDetailDto>.Success(lecture);
    }

    public async Task<ServiceResult<int>> CreateAsync(LectureFormDto dto, CancellationToken ct = default)
    {
        if (!CanManageLectures())
            return ServiceResult<int>.Forbidden();

        var groupExists = await _db.Groups.AsNoTracking().AnyAsync(g => g.Id == dto.GroupId, ct);
        if (!groupExists)
            return ServiceResult<int>.NotFound("Group not found.");

        if (!await _ownership.CanAccessGroupAsync(dto.GroupId, ct))
            return ServiceResult<int>.Forbidden();

        var validationError = ValidateLectureInput(dto);
        if (validationError != null)
            return ServiceResult<int>.Validation(validationError);

        var lecture = new Lecture
        {
            GroupId = dto.GroupId,
            Title = dto.Title.Trim(),
            Description = string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description.Trim(),
            FilePath = string.IsNullOrWhiteSpace(dto.FilePath) ? null : dto.FilePath.Trim(),
            VideoUrl = string.IsNullOrWhiteSpace(dto.VideoUrl) ? null : dto.VideoUrl.Trim(),
            TextContent = string.IsNullOrWhiteSpace(dto.TextContent) ? null : dto.TextContent.Trim()
        };

        await using var tx = await TransactionHelper.BeginIfRelationalAsync(_db, ct);

        _db.Lectures.Add(lecture);
        await _db.SaveChangesAsync(ct);

        // Part 4.9: New lecture uploaded -> active enrolled students in the group (in-app)
        var studentUserIds = await _db.Enrollments.AsNoTracking()
            .Where(e => e.GroupId == dto.GroupId
                        && e.Status == EnrollmentStatus.Active
                        && !e.Student.IsDeleted)
            .Select(e => e.Student.UserId)
            .Where(uid => !string.IsNullOrEmpty(uid))
            .Distinct()
            .ToListAsync(ct);

        foreach (var uid in studentUserIds)
        {
            _notifications.StageInApp(
                uid,
                $"محاضرة جديدة / New Lecture: {lecture.Title}",
                $"تمت إضافة محاضرة جديدة: {lecture.Title}. / A new lecture '{lecture.Title}' was published.",
                NotificationType.Lecture,
                $"/Lectures/Details/{lecture.Id}");
        }

        if (studentUserIds.Count > 0)
            await _db.SaveChangesAsync(ct);

        if (tx != null) await tx.CommitAsync(ct);

        return ServiceResult<int>.Success(lecture.Id);
    }

    public async Task<ServiceResult> UpdateAsync(LectureFormDto dto, CancellationToken ct = default)
    {
        if (!CanManageLectures())
            return ServiceResult.Forbidden();

        var lecture = await _db.Lectures.FirstOrDefaultAsync(l => l.Id == dto.Id, ct);
        if (lecture == null)
            return ServiceResult.NotFound("Lecture not found.");

        if (!await _ownership.CanAccessGroupAsync(lecture.GroupId, ct)
            || !await _ownership.CanAccessGroupAsync(dto.GroupId, ct))
        {
            return ServiceResult.Forbidden();
        }

        if (string.IsNullOrWhiteSpace(dto.Title))
            return ServiceResult.Validation("Lecture title is required.");

        if (!string.IsNullOrWhiteSpace(dto.VideoUrl) && !IsValidHttpUrl(dto.VideoUrl))
            return ServiceResult.Validation("Video URL must be a valid http or https link.");

        var effectiveFilePath = dto.RemoveExistingFile
            ? dto.FilePath
            : (!string.IsNullOrWhiteSpace(dto.FilePath) ? dto.FilePath : lecture.FilePath);

        if (string.IsNullOrWhiteSpace(effectiveFilePath)
            && string.IsNullOrWhiteSpace(dto.VideoUrl)
            && string.IsNullOrWhiteSpace(dto.TextContent))
        {
            return ServiceResult.Validation("Provide a file, an external video link, or text notes.");
        }

        lecture.GroupId = dto.GroupId;
        lecture.Title = dto.Title.Trim();
        lecture.Description = string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description.Trim();
        lecture.FilePath = string.IsNullOrWhiteSpace(effectiveFilePath) ? null : effectiveFilePath.Trim();
        lecture.VideoUrl = string.IsNullOrWhiteSpace(dto.VideoUrl) ? null : dto.VideoUrl.Trim();
        lecture.TextContent = string.IsNullOrWhiteSpace(dto.TextContent) ? null : dto.TextContent.Trim();

        await _db.SaveChangesAsync(ct);
        return ServiceResult.Success();
    }

    public async Task<ServiceResult> DeleteAsync(int id, CancellationToken ct = default)
    {
        if (!CanManageLectures())
            return ServiceResult.Forbidden();

        var lecture = await _db.Lectures.FirstOrDefaultAsync(l => l.Id == id, ct);
        if (lecture == null)
            return ServiceResult.NotFound("Lecture not found.");

        if (!await _ownership.CanAccessGroupAsync(lecture.GroupId, ct))
            return ServiceResult.Forbidden();

        _db.Lectures.Remove(lecture);
        await _db.SaveChangesAsync(ct);
        return ServiceResult.Success();
    }

    public async Task<ServiceResult<StoredFileDownloadDto>> GetFileForDownloadAsync(int id, CancellationToken ct = default)
    {
        if (!_currentUser.IsAuthenticated || _currentUser.IsInRole(nameof(RoleName.Assistant)))
            return ServiceResult<StoredFileDownloadDto>.Forbidden();

        var lecture = await _db.Lectures.AsNoTracking()
            .Where(l => l.Id == id)
            .Select(l => new { l.GroupId, l.Title, l.FilePath })
            .FirstOrDefaultAsync(ct);

        if (lecture == null)
            return ServiceResult<StoredFileDownloadDto>.NotFound("Lecture not found.");

        // BR-04, BR-07, BR-15: strictly group-enrolled students, owning teacher, or admin
        if (!await _ownership.CanAccessGroupAsync(lecture.GroupId, ct))
            return ServiceResult<StoredFileDownloadDto>.Forbidden();

        if (string.IsNullOrWhiteSpace(lecture.FilePath))
            return ServiceResult<StoredFileDownloadDto>.NotFound("No file is attached to this lecture.");

        var ext = Path.GetExtension(lecture.FilePath);
        var safeTitle = string.Concat(lecture.Title.Where(c => !Path.GetInvalidFileNameChars().Contains(c))).Trim();
        if (string.IsNullOrWhiteSpace(safeTitle)) safeTitle = $"lecture-{id}";

        return ServiceResult<StoredFileDownloadDto>.Success(
            new StoredFileDownloadDto(lecture.FilePath, $"{safeTitle}{ext}"));
    }

    public async Task<IReadOnlyList<LookupOptionDto>> GetManageableGroupOptionsAsync(CancellationToken ct = default)
    {
        if (!CanManageLectures()) return Array.Empty<LookupOptionDto>();

        var query = _db.Groups.AsNoTracking().Where(g => g.IsActive);
        if (_currentUser.IsInRole(nameof(RoleName.Teacher)) && _currentUser.TeacherId.HasValue)
        {
            var tid = _currentUser.TeacherId.Value;
            query = query.Where(g => g.TeacherId == tid);
        }

        return await query.OrderBy(g => g.Name)
            .Select(g => new LookupOptionDto(g.Id, $"{g.Name} ({g.Course.Name})"))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<LookupOptionDto>> GetAccessibleGroupOptionsAsync(CancellationToken ct = default)
    {
        if (!_currentUser.IsAuthenticated || _currentUser.IsInRole(nameof(RoleName.Assistant)))
            return Array.Empty<LookupOptionDto>();

        var query = _db.Groups.AsNoTracking().Where(g => g.IsActive);
        if (_currentUser.IsInRole(nameof(RoleName.Teacher)) && _currentUser.TeacherId.HasValue)
        {
            var tid = _currentUser.TeacherId.Value;
            query = query.Where(g => g.TeacherId == tid);
        }
        else if (_currentUser.IsInRole(nameof(RoleName.Student)) && _currentUser.StudentId.HasValue)
        {
            var sid = _currentUser.StudentId.Value;
            query = query.Where(g => g.Enrollments.Any(e => e.StudentId == sid && e.Status == EnrollmentStatus.Active));
        }

        return await query.OrderBy(g => g.Name)
            .Select(g => new LookupOptionDto(g.Id, $"{g.Name} ({g.Course.Name})"))
            .ToListAsync(ct);
    }

    private bool CanManageLectures() =>
        _currentUser.IsAuthenticated
        && (_currentUser.IsInRole(nameof(RoleName.Admin)) || _currentUser.IsInRole(nameof(RoleName.Teacher)));

    private static string? ValidateLectureInput(LectureFormDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Title))
            return "Lecture title is required.";

        if (!string.IsNullOrWhiteSpace(dto.VideoUrl) && !IsValidHttpUrl(dto.VideoUrl))
            return "Video URL must be a valid http or https link.";

        if (string.IsNullOrWhiteSpace(dto.FilePath)
            && string.IsNullOrWhiteSpace(dto.VideoUrl)
            && string.IsNullOrWhiteSpace(dto.TextContent))
        {
            return "Provide a file, an external video link, or text notes.";
        }

        return null;
    }

    private static bool IsValidHttpUrl(string url) =>
        Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
}
