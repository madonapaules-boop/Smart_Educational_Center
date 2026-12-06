using Microsoft.EntityFrameworkCore;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;
using SmartCenter.BLL.Interfaces;
using SmartCenter.DAL.Data;
using SmartCenter.DAL.Enums;

namespace SmartCenter.BLL.Services;

// ═══════════ HANDOFF ═══════════════════════════════════════════════════════
// Task:        T3.1 | Owner: Notifications/Parent/Pay | Status: DONE
// What exists: Parent Portal service strictly scoped to ParentStudent linkage
//              (BR-04, BR-07, NFR3): children overview, progress, dues, receipts.
// ═══════════════════════════════════════════════════════════════════════════
public class ParentPortalService : IParentPortalService
{
    private readonly ApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IOwnershipService _ownership;
    private readonly INotificationService _notifications;

    public ParentPortalService(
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

    public async Task<IReadOnlyList<ParentChildOverviewDto>> GetMyChildrenAsync(CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(nameof(RoleName.Parent)) || !_currentUser.ParentId.HasValue)
            return Array.Empty<ParentChildOverviewDto>();

        var parentId = _currentUser.ParentId.Value;

        var links = await _db.ParentStudents.AsNoTracking()
            .Where(ps => ps.ParentId == parentId && !ps.Student.IsDeleted)
            .Select(ps => new
            {
                ps.StudentId,
                ps.Student.FullName,
                ps.Student.StudentCode,
                ps.Student.GradeLevel,
                ps.Relationship
            })
            .ToListAsync(ct);

        var result = new List<ParentChildOverviewDto>(links.Count);

        foreach (var child in links)
        {
            var activeGroups = await _db.Enrollments.AsNoTracking()
                .CountAsync(e => e.StudentId == child.StudentId && e.Status == EnrollmentStatus.Active, ct);

            var attCounts = await _db.Attendances.AsNoTracking()
                .Where(a => a.StudentId == child.StudentId)
                .GroupBy(a => 1)
                .Select(g => new
                {
                    Total = g.Count(),
                    Attended = g.Count(x => x.Status == AttendanceStatus.Present || x.Status == AttendanceStatus.Late)
                })
                .FirstOrDefaultAsync(ct);

            var attRate = attCounts == null || attCounts.Total == 0
                ? 100m
                : decimal.Round((attCounts.Attended * 100m) / attCounts.Total, 1);

            var quizPercentages = await _db.QuizAttempts.AsNoTracking()
                .Where(qa => qa.StudentId == child.StudentId && qa.Status == AttemptStatus.Graded && qa.TotalScore.HasValue && qa.Quiz.TotalPoints > 0)
                .OrderByDescending(qa => qa.SubmittedAt)
                .Take(5)
                .Select(qa => (qa.TotalScore!.Value * 100m) / qa.Quiz.TotalPoints)
                .ToListAsync(ct);

            decimal? quizAvg = quizPercentages.Count > 0
                ? decimal.Round(quizPercentages.Average(), 1)
                : null;

            var subs = await _db.Subscriptions.AsNoTracking()
                .Where(s => s.StudentId == child.StudentId && s.Status != SubscriptionStatus.Cancelled)
                .Select(s => new
                {
                    s.NetAmount,
                    Paid = s.Payments.Where(p => p.Status == PaymentStatus.Completed).Sum(p => (decimal?)p.Amount) ?? 0m,
                    OverdueInst = s.Installments.Count(i => i.Status == InstallmentStatus.Overdue || (i.DueDate < DateTime.UtcNow && i.PaidAmount < i.Amount))
                })
                .ToListAsync(ct);

            var remaining = subs.Sum(s => Math.Max(0m, s.NetAmount - s.Paid));
            var overdueCount = subs.Sum(s => s.OverdueInst);

            result.Add(new ParentChildOverviewDto(
                child.StudentId,
                child.FullName,
                child.StudentCode,
                child.GradeLevel,
                child.Relationship,
                activeGroups,
                attRate,
                quizAvg,
                decimal.Round(remaining, 2),
                overdueCount));
        }

        return result;
    }

    public async Task<ServiceResult<ParentChildProgressDto>> GetChildProgressAsync(int studentId, CancellationToken ct = default)
    {
        if (!await _ownership.CanAccessStudentAsync(studentId, ct))
            return ServiceResult<ParentChildProgressDto>.Forbidden();

        var student = await _db.Students.AsNoTracking()
            .Where(s => s.Id == studentId && !s.IsDeleted)
            .Select(s => new { s.Id, s.FullName, s.StudentCode, s.GradeLevel })
            .FirstOrDefaultAsync(ct);

        if (student == null)
            return ServiceResult<ParentChildProgressDto>.NotFound("Student not found.");

        var activeGroups = await _db.Enrollments.AsNoTracking()
            .Where(e => e.StudentId == studentId && e.Status == EnrollmentStatus.Active)
            .Select(e => e.Group.Name)
            .ToListAsync(ct);

        var recentAtt = await _db.Attendances.AsNoTracking()
            .Where(a => a.StudentId == studentId)
            .OrderByDescending(a => a.Session.StartAtUtc)
            .Take(20)
            .Select(a => new ChildAttendanceRowDto(
                a.Session.StartAtUtc,
                a.Session.Group.Name,
                a.Status,
                a.CheckedInAt))
            .ToListAsync(ct);

        var totalAtt = await _db.Attendances.AsNoTracking().CountAsync(a => a.StudentId == studentId, ct);
        var presentAtt = await _db.Attendances.AsNoTracking().CountAsync(
            a => a.StudentId == studentId && (a.Status == AttendanceStatus.Present || a.Status == AttendanceStatus.Late), ct);
        var attRate = totalAtt == 0 ? 100m : decimal.Round((presentAtt * 100m) / totalAtt, 1);

        var assignmentGrades = await _db.AssignmentSubmissions.AsNoTracking()
            .Where(s => s.StudentId == studentId && s.Status == SubmissionStatus.Graded && s.Score.HasValue)
            .Select(s => new ChildGradeRowDto(
                "Assignment",
                s.Assignment.Group.Name,
                s.Assignment.Title,
                s.Score!.Value,
                s.Assignment.MaxScore,
                s.GradedAt ?? s.CreatedAt))
            .ToListAsync(ct);

        var quizGrades = await _db.QuizAttempts.AsNoTracking()
            .Where(qa => qa.StudentId == studentId && qa.Status == AttemptStatus.Graded && qa.TotalScore.HasValue)
            .Select(qa => new ChildGradeRowDto(
                "Quiz",
                qa.Quiz.Group.Name,
                qa.Quiz.Title,
                qa.TotalScore!.Value,
                qa.Quiz.TotalPoints,
                qa.SubmittedAt ?? qa.StartedAt))
            .ToListAsync(ct);

        var manualGrades = await _db.Grades.AsNoTracking()
            .Where(g => g.StudentId == studentId)
            .Select(g => new ChildGradeRowDto(
                "Manual",
                g.Group.Name,
                g.Title,
                g.Score,
                g.MaxScore,
                g.CreatedAt))
            .ToListAsync(ct);

        var allGrades = assignmentGrades
            .Concat(quizGrades)
            .Concat(manualGrades)
            .OrderByDescending(x => x.DateUtc)
            .Take(30)
            .ToList();

        return ServiceResult<ParentChildProgressDto>.Success(new ParentChildProgressDto(
            student.Id,
            student.FullName,
            student.StudentCode,
            student.GradeLevel,
            attRate,
            activeGroups,
            recentAtt,
            allGrades));
    }

    public async Task<IReadOnlyList<ParentDueItemDto>> GetMyDuesAsync(CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(nameof(RoleName.Parent)) || !_currentUser.ParentId.HasValue)
            return Array.Empty<ParentDueItemDto>();

        var parentId = _currentUser.ParentId.Value;
        var centerPhone = await _db.Centers.AsNoTracking()
            .Select(c => c.ContactPhone)
            .FirstOrDefaultAsync(ct);

        var subs = await _db.Subscriptions.AsNoTracking()
            .Where(s => s.Status != SubscriptionStatus.Cancelled
                     && _db.ParentStudents.Any(ps => ps.ParentId == parentId && ps.StudentId == s.StudentId))
            .Select(s => new
            {
                s.Id,
                s.StudentId,
                StudentName = s.Student.FullName,
                GroupName = s.Group.Name,
                s.NetAmount,
                s.Status,
                Paid = s.Payments.Where(p => p.Status == PaymentStatus.Completed).Sum(p => (decimal?)p.Amount) ?? 0m,
                NextInstallment = s.Installments
                    .Where(i => i.PaidAmount < i.Amount)
                    .OrderBy(i => i.DueDate)
                    .Select(i => new { i.Id, i.DueDate, Remaining = i.Amount - i.PaidAmount, i.Status })
                    .FirstOrDefault()
            })
            .ToListAsync(ct);

        var now = DateTime.UtcNow;
        var items = new List<ParentDueItemDto>();

        foreach (var s in subs)
        {
            var remaining = decimal.Round(Math.Max(0m, s.NetAmount - s.Paid), 2);
            if (remaining <= 0m) continue;

            var dueAmount = s.NextInstallment != null
                ? Math.Min(remaining, decimal.Round(s.NextInstallment.Remaining, 2))
                : remaining;
            var isOverdue = s.Status == SubscriptionStatus.Overdue
                         || (s.NextInstallment != null && (s.NextInstallment.Status == InstallmentStatus.Overdue || s.NextInstallment.DueDate < now));

            var waText = $"مرحباً، أستفسر عن سداد مستحقات الطالب {s.StudentName} ({s.GroupName}) بمبلغ {dueAmount:N2} EGP.";
            var waUrl = _notifications.BuildWhatsAppLink(centerPhone, waText);

            items.Add(new ParentDueItemDto(
                s.Id,
                s.NextInstallment?.Id,
                s.StudentId,
                s.StudentName,
                s.GroupName,
                s.NetAmount,
                decimal.Round(s.Paid, 2),
                dueAmount,
                s.NextInstallment?.DueDate,
                isOverdue,
                isOverdue ? nameof(SubscriptionStatus.Overdue) : s.Status.ToString(),
                string.IsNullOrEmpty(waUrl) ? null : waUrl));
        }

        return items;
    }

    public async Task<IReadOnlyList<ParentReceiptItemDto>> GetMyReceiptsAsync(CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(nameof(RoleName.Parent)) || !_currentUser.ParentId.HasValue)
            return Array.Empty<ParentReceiptItemDto>();

        var parentId = _currentUser.ParentId.Value;

        return await _db.Payments.AsNoTracking()
            .Where(p => p.Status == PaymentStatus.Completed
                     && _db.ParentStudents.Any(ps => ps.ParentId == parentId && ps.StudentId == p.Subscription.StudentId))
            .OrderByDescending(p => p.PaidAt)
            .Select(p => new ParentReceiptItemDto(
                p.Id,
                p.SubscriptionId,
                p.Subscription.Student.FullName,
                p.Subscription.Group.Name,
                p.Amount,
                p.Method,
                p.ReceiptNumber,
                p.PaidAt))
            .ToListAsync(ct);
    }
}
