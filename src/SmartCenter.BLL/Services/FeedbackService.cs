using Microsoft.EntityFrameworkCore;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;
using SmartCenter.BLL.Interfaces;
using SmartCenter.DAL.Data;
using SmartCenter.DAL.Entities;
using SmartCenter.DAL.Enums;

namespace SmartCenter.BLL.Services;

// ═══════════ HANDOFF ═══════════════════════════════════════════════════════
// Task:        T3.1 | Owner: Notifications/Parent/Pay | Status: DONE
// What exists: Student feedback survey service (FR40) scoped by role/ownership.
// ═══════════════════════════════════════════════════════════════════════════
public class FeedbackService : IFeedbackService
{
    private readonly ApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;

    public FeedbackService(ApplicationDbContext db, ICurrentUserService currentUser)
    {
        _db = db;
        _currentUser = currentUser;
    }

    public async Task<PagedResult<StudentFeedbackListItemDto>> GetPagedAsync(
        int? groupId,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default)
    {
        var (page, size) = PagedResult<StudentFeedbackListItemDto>.Normalize(pageNumber, pageSize);

        if (!_currentUser.IsAuthenticated)
            return new PagedResult<StudentFeedbackListItemDto> { PageNumber = page, PageSize = size };

        var query = _db.StudentFeedbacks.AsNoTracking().AsQueryable();

        if (_currentUser.IsInRole(nameof(RoleName.Admin)))
        {
            // All feedback
        }
        else if (_currentUser.IsInRole(nameof(RoleName.Teacher)) && _currentUser.TeacherId.HasValue)
        {
            var tid = _currentUser.TeacherId.Value;
            query = query.Where(f => f.TeacherId == tid || (f.Group != null && f.Group.TeacherId == tid));
        }
        else if (_currentUser.IsInRole(nameof(RoleName.Student)) && _currentUser.StudentId.HasValue)
        {
            var sid = _currentUser.StudentId.Value;
            query = query.Where(f => f.StudentId == sid);
        }
        else
        {
            return new PagedResult<StudentFeedbackListItemDto> { PageNumber = page, PageSize = size };
        }

        if (groupId.HasValue)
        {
            query = query.Where(f => f.GroupId == groupId.Value);
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(f => f.CreatedAt)
            .Skip((page - 1) * size)
            .Take(size)
            .Select(f => new StudentFeedbackListItemDto(
                f.Id,
                f.StudentId,
                f.Student.FullName,
                f.GroupId,
                f.Group != null ? f.Group.Name : null,
                f.TeacherId,
                f.Teacher != null ? f.Teacher.FullName : null,
                f.Rating,
                f.Comment,
                f.CreatedAt))
            .ToListAsync(ct);

        return new PagedResult<StudentFeedbackListItemDto>
        {
            Items = items,
            PageNumber = page,
            PageSize = size,
            TotalCount = total
        };
    }

    public async Task<ServiceResult<int>> SubmitAsync(StudentFeedbackCreateDto dto, CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(nameof(RoleName.Student)) || !_currentUser.StudentId.HasValue)
            return ServiceResult<int>.Forbidden("Only students can submit feedback surveys.");

        if (dto.Rating is < 1 or > 5)
            return ServiceResult<int>.Validation("Rating must be between 1 and 5.");

        var studentId = _currentUser.StudentId.Value;
        var enrollment = await _db.Enrollments.AsNoTracking()
            .Where(e => e.StudentId == studentId && e.GroupId == dto.GroupId && e.Status == EnrollmentStatus.Active)
            .Select(e => new { e.GroupId, e.Group.TeacherId })
            .FirstOrDefaultAsync(ct);

        if (enrollment == null)
            return ServiceResult<int>.Forbidden("You can only submit feedback for groups you are actively enrolled in.");

        var feedback = new StudentFeedback
        {
            StudentId = studentId,
            GroupId = enrollment.GroupId,
            TeacherId = enrollment.TeacherId,
            Rating = dto.Rating,
            Comment = string.IsNullOrWhiteSpace(dto.Comment) ? null : dto.Comment.Trim()
        };

        _db.StudentFeedbacks.Add(feedback);
        await _db.SaveChangesAsync(ct);

        return ServiceResult<int>.Success(feedback.Id);
    }
}
