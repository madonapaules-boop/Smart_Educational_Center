using Microsoft.EntityFrameworkCore;
using SmartCenter.BLL.Interfaces;
using SmartCenter.DAL.Data;
using SmartCenter.DAL.Enums;

namespace SmartCenter.BLL.Services;

// ═══════════ HANDOFF ═══════════════════════════════════════════════════════
// Task:        T2.1 | Owner: Foundation | Status: DONE
// What exists: Central record-level authorization service (BR-04, BR-07, BR-14).
//              Checks Admin, Teacher->Group, Student->Self/Group, Parent->Child,
//              and Assistant configurable permissions.
// Used by:     All BLL services (T2.2–T3.3)
// ═══════════════════════════════════════════════════════════════════════════
public class OwnershipService : IOwnershipService
{
    private readonly ApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;

    public OwnershipService(ApplicationDbContext db, ICurrentUserService currentUser)
    {
        _db = db;
        _currentUser = currentUser;
    }

    public async Task<bool> CanAccessStudentAsync(int studentId, CancellationToken ct = default)
    {
        if (!_currentUser.IsAuthenticated) return false;
        if (_currentUser.IsInRole(nameof(RoleName.Admin))) return true;

        if (_currentUser.IsInRole(nameof(RoleName.Assistant)))
        {
            return await HasAssistantPermissionAsync("CanViewStudents", ct);
        }

        if (_currentUser.IsInRole(nameof(RoleName.Student)))
        {
            return _currentUser.StudentId == studentId;
        }

        if (_currentUser.IsInRole(nameof(RoleName.Parent)) && _currentUser.ParentId.HasValue)
        {
            return await _db.ParentStudents.AsNoTracking()
                .AnyAsync(ps => ps.ParentId == _currentUser.ParentId.Value && ps.StudentId == studentId, ct);
        }

        if (_currentUser.IsInRole(nameof(RoleName.Teacher)) && _currentUser.TeacherId.HasValue)
        {
            return await _db.Enrollments.AsNoTracking()
                .AnyAsync(e => e.StudentId == studentId
                            && e.Status == EnrollmentStatus.Active
                            && e.Group.TeacherId == _currentUser.TeacherId.Value, ct);
        }

        return false;
    }

    public async Task<bool> CanAccessGroupAsync(int groupId, CancellationToken ct = default)
    {
        if (!_currentUser.IsAuthenticated) return false;
        if (_currentUser.IsInRole(nameof(RoleName.Admin))) return true;

        if (_currentUser.IsInRole(nameof(RoleName.Assistant)))
        {
            return await HasAssistantPermissionAsync("CanViewStudents", ct)
                || await HasAssistantPermissionAsync("CanTakeAttendance", ct)
                || await HasAssistantPermissionAsync("CanManageSchedule", ct);
        }

        if (_currentUser.IsInRole(nameof(RoleName.Teacher)) && _currentUser.TeacherId.HasValue)
        {
            return await _db.Groups.AsNoTracking()
                .AnyAsync(g => g.Id == groupId && g.TeacherId == _currentUser.TeacherId.Value, ct);
        }

        if (_currentUser.IsInRole(nameof(RoleName.Student)) && _currentUser.StudentId.HasValue)
        {
            return await _db.Enrollments.AsNoTracking()
                .AnyAsync(e => e.GroupId == groupId
                            && e.StudentId == _currentUser.StudentId.Value
                            && e.Status == EnrollmentStatus.Active, ct);
        }

        if (_currentUser.IsInRole(nameof(RoleName.Parent)) && _currentUser.ParentId.HasValue)
        {
            return await _db.Enrollments.AsNoTracking()
                .AnyAsync(e => e.GroupId == groupId
                            && e.Status == EnrollmentStatus.Active
                            && _db.ParentStudents.Any(ps => ps.ParentId == _currentUser.ParentId.Value && ps.StudentId == e.StudentId), ct);
        }

        return false;
    }

    public async Task<bool> CanAccessSessionAsync(int sessionId, CancellationToken ct = default)
    {
        var groupId = await _db.Sessions.AsNoTracking()
            .Where(s => s.Id == sessionId)
            .Select(s => (int?)s.GroupId)
            .FirstOrDefaultAsync(ct);

        return groupId.HasValue && await CanAccessGroupAsync(groupId.Value, ct);
    }

    public async Task<bool> CanAccessAssignmentAsync(int assignmentId, CancellationToken ct = default)
    {
        var groupId = await _db.Assignments.AsNoTracking()
            .Where(a => a.Id == assignmentId)
            .Select(a => (int?)a.GroupId)
            .FirstOrDefaultAsync(ct);

        return groupId.HasValue && await CanAccessGroupAsync(groupId.Value, ct);
    }

    public async Task<bool> CanAccessSubmissionAsync(int submissionId, CancellationToken ct = default)
    {
        if (!_currentUser.IsAuthenticated) return false;
        if (_currentUser.IsInRole(nameof(RoleName.Admin))) return true;

        var info = await _db.AssignmentSubmissions.AsNoTracking()
            .Where(s => s.Id == submissionId)
            .Select(s => new { s.StudentId, s.Assignment.Group.TeacherId })
            .FirstOrDefaultAsync(ct);

        if (info == null) return false;

        if (_currentUser.IsInRole(nameof(RoleName.Teacher)))
            return _currentUser.TeacherId == info.TeacherId;

        if (_currentUser.IsInRole(nameof(RoleName.Student)))
            return _currentUser.StudentId == info.StudentId;

        if (_currentUser.IsInRole(nameof(RoleName.Parent)) && _currentUser.ParentId.HasValue)
        {
            return await _db.ParentStudents.AsNoTracking()
                .AnyAsync(ps => ps.ParentId == _currentUser.ParentId.Value && ps.StudentId == info.StudentId, ct);
        }

        return false;
    }

    public async Task<bool> CanAccessQuizAsync(int quizId, CancellationToken ct = default)
    {
        var groupId = await _db.Quizzes.AsNoTracking()
            .Where(q => q.Id == quizId)
            .Select(q => (int?)q.GroupId)
            .FirstOrDefaultAsync(ct);

        return groupId.HasValue && await CanAccessGroupAsync(groupId.Value, ct);
    }

    public async Task<bool> CanAccessSubscriptionAsync(int subscriptionId, CancellationToken ct = default)
    {
        if (!_currentUser.IsAuthenticated) return false;
        if (_currentUser.IsInRole(nameof(RoleName.Admin))) return true;

        if (_currentUser.IsInRole(nameof(RoleName.Assistant)))
            return await HasAssistantPermissionAsync("CanRecordPayments", ct);

        var studentId = await _db.Subscriptions.AsNoTracking()
            .Where(s => s.Id == subscriptionId)
            .Select(s => (int?)s.StudentId)
            .FirstOrDefaultAsync(ct);

        if (!studentId.HasValue) return false;

        if (_currentUser.IsInRole(nameof(RoleName.Student)))
            return _currentUser.StudentId == studentId.Value;

        if (_currentUser.IsInRole(nameof(RoleName.Parent)) && _currentUser.ParentId.HasValue)
        {
            return await _db.ParentStudents.AsNoTracking()
                .AnyAsync(ps => ps.ParentId == _currentUser.ParentId.Value && ps.StudentId == studentId.Value, ct);
        }

        return false;
    }

    public async Task<bool> CanAccessPaymentAsync(int paymentId, CancellationToken ct = default)
    {
        var subscriptionId = await _db.Payments.AsNoTracking()
            .Where(p => p.Id == paymentId)
            .Select(p => (int?)p.SubscriptionId)
            .FirstOrDefaultAsync(ct);

        return subscriptionId.HasValue && await CanAccessSubscriptionAsync(subscriptionId.Value, ct);
    }

    public async Task<bool> HasAssistantPermissionAsync(string permissionKey, CancellationToken ct = default)
    {
        if (!_currentUser.IsAuthenticated) return false;
        if (_currentUser.IsInRole(nameof(RoleName.Admin))) return true;
        if (!_currentUser.IsInRole(nameof(RoleName.Assistant)) || !_currentUser.AssistantId.HasValue) return false;

        var assistant = await _db.Assistants.AsNoTracking()
            .Where(a => a.Id == _currentUser.AssistantId.Value)
            .Select(a => new
            {
                a.CanTakeAttendance,
                a.CanRecordPayments,
                a.CanViewStudents,
                a.CanManageSchedule,
                a.CanViewReports
            })
            .FirstOrDefaultAsync(ct);

        if (assistant == null) return false;

        return permissionKey switch
        {
            "CanTakeAttendance" => assistant.CanTakeAttendance,
            "CanRecordPayments" => assistant.CanRecordPayments,
            "CanViewStudents" => assistant.CanViewStudents,
            "CanManageSchedule" => assistant.CanManageSchedule,
            "CanViewReports" => assistant.CanViewReports,
            _ => false
        };
    }
}
