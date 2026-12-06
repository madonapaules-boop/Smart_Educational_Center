using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;
using SmartCenter.BLL.Interfaces;
using SmartCenter.DAL.Data;
using SmartCenter.DAL.Enums;

namespace SmartCenter.BLL.Services;

// ═══════════ HANDOFF ═══════════════════════════════════════════════════════
// Task:        T3.2 | Owner: Dashboards, Reports & Public Site | Status: DONE
// What exists: ReportService implementing Financial, Attendance, and Academic
//              Performance reports + ClosedXML Excel exports with role & group
//              isolation (FR42, BR-04, BR-12, BR-14).
// ═══════════════════════════════════════════════════════════════════════════
public class ReportService : IReportService
{
    private readonly ApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IOwnershipService _ownership;

    public ReportService(
        ApplicationDbContext db,
        ICurrentUserService currentUser,
        IOwnershipService ownership)
    {
        _db = db;
        _currentUser = currentUser;
        _ownership = ownership;
    }

    public async Task<ServiceResult<FinancialReportDto>> GetFinancialReportAsync(
        DateTime? fromDateCairo,
        DateTime? toDateCairo,
        int? groupId,
        CancellationToken ct = default)
    {
        if (!await CanAccessFinancialReportsAsync(ct))
            return ServiceResult<FinancialReportDto>.Forbidden();

        var todayCairo = CairoTimeConverter.ToCairo(DateTime.UtcNow).Date;
        var fromCairo = fromDateCairo?.Date ?? new DateTime(todayCairo.Year, todayCairo.Month, 1);
        var toCairo = toDateCairo?.Date ?? todayCairo;
        if (toCairo < fromCairo)
            return ServiceResult<FinancialReportDto>.Validation("End date cannot precede start date.");

        var fromUtc = CairoTimeConverter.ToUtc(fromCairo);
        var toUtcExclusive = CairoTimeConverter.ToUtc(toCairo.AddDays(1));

        var currency = await _db.Centers.AsNoTracking()
            .Select(c => c.CurrencyLabel)
            .FirstOrDefaultAsync(ct) ?? "EGP";

        var paymentQuery = _db.Payments.AsNoTracking()
            .Where(p => p.PaidAt >= fromUtc && p.PaidAt < toUtcExclusive);

        if (groupId.HasValue)
            paymentQuery = paymentQuery.Where(p => p.Subscription.GroupId == groupId.Value);

        var payments = await paymentQuery
            .OrderByDescending(p => p.PaidAt)
            .Select(p => new FinancialReportPaymentRowDto(
                p.Id,
                p.ReceiptNumber ?? $"PAY-{p.Id:D6}",
                p.Subscription.Student.FullName,
                p.Subscription.Student.StudentCode,
                p.Subscription.Group.Name,
                p.Amount,
                p.Method,
                p.Status,
                p.PaidAt))
            .ToListAsync(ct);

        var totalCollected = decimal.Round(payments.Where(p => p.Status == PaymentStatus.Completed).Sum(p => p.Amount), 2);
        var totalRefunded = decimal.Round(payments.Where(p => p.Status == PaymentStatus.Refunded).Sum(p => Math.Abs(p.Amount)), 2);
        var netRevenue = decimal.Round(totalCollected - totalRefunded, 2);

        var totalExpenses = await _db.Expenses.AsNoTracking()
            .Where(e => e.Date >= fromUtc && e.Date < toUtcExclusive)
            .SumAsync(e => (decimal?)e.Amount, ct) ?? 0m;
        totalExpenses = decimal.Round(totalExpenses, 2);

        var todayStartUtc = CairoTimeConverter.ToUtc(todayCairo);
        var overdueQuery = _db.Installments.AsNoTracking()
            .Where(i => i.Subscription.Status != SubscriptionStatus.Cancelled
                        && i.PaidAmount < i.Amount
                        && (i.Status == InstallmentStatus.Overdue || i.DueDate < todayStartUtc));
        if (groupId.HasValue)
            overdueQuery = overdueQuery.Where(i => i.Subscription.GroupId == groupId.Value);

        var totalOverdue = decimal.Round(await overdueQuery.SumAsync(i => (decimal?)(i.Amount - i.PaidAmount), ct) ?? 0m, 2);

        return ServiceResult<FinancialReportDto>.Success(new FinancialReportDto
        {
            FromDateCairo = fromCairo,
            ToDateCairo = toCairo,
            GroupId = groupId,
            CurrencyLabel = currency,
            TotalCollected = totalCollected,
            TotalRefunded = totalRefunded,
            NetRevenue = netRevenue,
            TotalExpenses = totalExpenses,
            NetProfitOrLoss = decimal.Round(netRevenue - totalExpenses, 2),
            TotalOverdue = totalOverdue,
            Payments = payments
        });
    }

    public async Task<ServiceResult<byte[]>> ExportFinancialExcelAsync(
        DateTime? fromDateCairo,
        DateTime? toDateCairo,
        int? groupId,
        CancellationToken ct = default)
    {
        var reportRes = await GetFinancialReportAsync(fromDateCairo, toDateCairo, groupId, ct);
        if (!reportRes.Succeeded)
            return ServiceResult<byte[]>.Fail(reportRes.FailureKind, reportRes.ErrorMessage ?? "Forbidden");

        var r = reportRes.Data!;
        using var wb = new XLWorkbook();

        var summary = wb.Worksheets.Add("Summary");
        summary.Cell(1, 1).Value = "Metric";
        summary.Cell(1, 2).Value = $"Value ({r.CurrencyLabel})";
        summary.Row(1).Style.Font.Bold = true;
        summary.Cell(2, 1).Value = "Period";
        summary.Cell(2, 2).Value = $"{r.FromDateCairo:yyyy-MM-dd} to {r.ToDateCairo:yyyy-MM-dd}";
        summary.Cell(3, 1).Value = "Total Collected";
        summary.Cell(3, 2).Value = r.TotalCollected;
        summary.Cell(4, 1).Value = "Total Refunded";
        summary.Cell(4, 2).Value = r.TotalRefunded;
        summary.Cell(5, 1).Value = "Net Revenue";
        summary.Cell(5, 2).Value = r.NetRevenue;
        summary.Cell(6, 1).Value = "Total Expenses";
        summary.Cell(6, 2).Value = r.TotalExpenses;
        summary.Cell(7, 1).Value = "Net Profit / Loss";
        summary.Cell(7, 2).Value = r.NetProfitOrLoss;
        summary.Cell(8, 1).Value = "Total Overdue";
        summary.Cell(8, 2).Value = r.TotalOverdue;
        summary.Columns().AdjustToContents();

        var ws = wb.Worksheets.Add("Payments");
        var headers = new[] { "Receipt #", "Student", "Code", "Group", "Amount", "Method", "Status", "Paid At (Cairo)" };
        for (var c = 0; c < headers.Length; c++)
        {
            ws.Cell(1, c + 1).Value = headers[c];
            ws.Cell(1, c + 1).Style.Font.Bold = true;
        }

        for (var i = 0; i < r.Payments.Count; i++)
        {
            var p = r.Payments[i];
            var row = i + 2;
            ws.Cell(row, 1).Value = p.ReceiptNumber;
            ws.Cell(row, 2).Value = p.StudentName;
            ws.Cell(row, 3).Value = p.StudentCode;
            ws.Cell(row, 4).Value = p.GroupName;
            ws.Cell(row, 5).Value = p.Amount;
            ws.Cell(row, 6).Value = p.Method.ToString();
            ws.Cell(row, 7).Value = p.Status.ToString();
            ws.Cell(row, 8).Value = CairoTimeConverter.ToCairo(p.PaidAtUtc).ToString("yyyy-MM-dd HH:mm");
        }
        ws.Columns().AdjustToContents();

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ServiceResult<byte[]>.Success(ms.ToArray());
    }

    public async Task<ServiceResult<AttendanceReportDto>> GetAttendanceReportAsync(
        DateTime? fromDateCairo,
        DateTime? toDateCairo,
        int? groupId,
        CancellationToken ct = default)
    {
        var access = await ValidateAcademicReportAccessAsync(groupId, ct);
        if (!access.Succeeded)
            return ServiceResult<AttendanceReportDto>.Fail(access.FailureKind, access.ErrorMessage ?? "Forbidden");

        var todayCairo = CairoTimeConverter.ToCairo(DateTime.UtcNow).Date;
        var fromCairo = fromDateCairo?.Date ?? todayCairo.AddDays(-30);
        var toCairo = toDateCairo?.Date ?? todayCairo;
        if (toCairo < fromCairo)
            return ServiceResult<AttendanceReportDto>.Validation("End date cannot precede start date.");

        var fromUtc = CairoTimeConverter.ToUtc(fromCairo);
        var toUtcExclusive = CairoTimeConverter.ToUtc(toCairo.AddDays(1));

        var query = _db.Attendances.AsNoTracking()
            .Where(a => !a.Student.IsDeleted
                        && a.Session.StartAtUtc >= fromUtc
                        && a.Session.StartAtUtc < toUtcExclusive);

        if (_currentUser.IsInRole(nameof(RoleName.Teacher)) && _currentUser.TeacherId.HasValue)
        {
            var tid = _currentUser.TeacherId.Value;
            query = query.Where(a => a.Session.Group.TeacherId == tid);
        }

        if (groupId.HasValue)
            query = query.Where(a => a.Session.GroupId == groupId.Value);

        var raw = await query
            .Select(a => new
            {
                a.StudentId,
                StudentName = a.Student.FullName,
                a.Student.StudentCode,
                a.Session.GroupId,
                GroupName = a.Session.Group.Name,
                a.Status
            })
            .ToListAsync(ct);

        var rows = raw
            .GroupBy(x => new { x.StudentId, x.StudentName, x.StudentCode, x.GroupId, x.GroupName })
            .Select(g =>
            {
                var total = g.Count();
                var present = g.Count(x => x.Status == AttendanceStatus.Present);
                var late = g.Count(x => x.Status == AttendanceStatus.Late);
                var absent = g.Count(x => x.Status == AttendanceStatus.Absent);
                var excused = g.Count(x => x.Status == AttendanceStatus.Excused);
                var rate = total > 0 ? decimal.Round(((present + late) * 100m) / total, 1) : 0m;

                return new AttendanceReportRowDto(
                    g.Key.StudentId,
                    g.Key.StudentName,
                    g.Key.StudentCode,
                    g.Key.GroupId,
                    g.Key.GroupName,
                    total,
                    present,
                    late,
                    absent,
                    excused,
                    rate);
            })
            .OrderBy(r => r.AttendanceRatePercent)
            .ThenBy(r => r.StudentName)
            .ToList();

        var totalRecords = raw.Count;
        var totalAttended = raw.Count(x => x.Status == AttendanceStatus.Present || x.Status == AttendanceStatus.Late);
        var overallRate = totalRecords > 0 ? decimal.Round((totalAttended * 100m) / totalRecords, 1) : 0m;

        return ServiceResult<AttendanceReportDto>.Success(new AttendanceReportDto
        {
            FromDateCairo = fromCairo,
            ToDateCairo = toCairo,
            GroupId = groupId,
            TotalRecords = totalRecords,
            OverallAttendanceRatePercent = overallRate,
            Rows = rows
        });
    }

    public async Task<ServiceResult<byte[]>> ExportAttendanceExcelAsync(
        DateTime? fromDateCairo,
        DateTime? toDateCairo,
        int? groupId,
        CancellationToken ct = default)
    {
        var reportRes = await GetAttendanceReportAsync(fromDateCairo, toDateCairo, groupId, ct);
        if (!reportRes.Succeeded)
            return ServiceResult<byte[]>.Fail(reportRes.FailureKind, reportRes.ErrorMessage ?? "Forbidden");

        var r = reportRes.Data!;
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Attendance");
        var headers = new[] { "Code", "Student", "Group", "Sessions", "Present", "Late", "Absent", "Excused", "Rate %" };
        for (var c = 0; c < headers.Length; c++)
        {
            ws.Cell(1, c + 1).Value = headers[c];
            ws.Cell(1, c + 1).Style.Font.Bold = true;
        }

        for (var i = 0; i < r.Rows.Count; i++)
        {
            var x = r.Rows[i];
            var row = i + 2;
            ws.Cell(row, 1).Value = x.StudentCode;
            ws.Cell(row, 2).Value = x.StudentName;
            ws.Cell(row, 3).Value = x.GroupName;
            ws.Cell(row, 4).Value = x.TotalSessions;
            ws.Cell(row, 5).Value = x.PresentCount;
            ws.Cell(row, 6).Value = x.LateCount;
            ws.Cell(row, 7).Value = x.AbsentCount;
            ws.Cell(row, 8).Value = x.ExcusedCount;
            ws.Cell(row, 9).Value = x.AttendanceRatePercent;
        }
        ws.Columns().AdjustToContents();

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ServiceResult<byte[]>.Success(ms.ToArray());
    }

    public async Task<ServiceResult<PerformanceReportDto>> GetPerformanceReportAsync(int? groupId, CancellationToken ct = default)
    {
        var access = await ValidateAcademicReportAccessAsync(groupId, ct);
        if (!access.Succeeded)
            return ServiceResult<PerformanceReportDto>.Fail(access.FailureKind, access.ErrorMessage ?? "Forbidden");

        var enrollQuery = _db.Enrollments.AsNoTracking()
            .Where(e => e.Status == EnrollmentStatus.Active && !e.Student.IsDeleted);

        if (_currentUser.IsInRole(nameof(RoleName.Teacher)) && _currentUser.TeacherId.HasValue)
        {
            var tid = _currentUser.TeacherId.Value;
            enrollQuery = enrollQuery.Where(e => e.Group.TeacherId == tid);
        }

        if (groupId.HasValue)
            enrollQuery = enrollQuery.Where(e => e.GroupId == groupId.Value);

        var enrollments = await enrollQuery
            .Select(e => new
            {
                e.StudentId,
                StudentName = e.Student.FullName,
                e.Student.StudentCode,
                e.GroupId,
                GroupName = e.Group.Name
            })
            .OrderBy(e => e.GroupName)
            .ThenBy(e => e.StudentName)
            .ToListAsync(ct);

        var studentIds = enrollments.Select(e => e.StudentId).Distinct().ToList();
        var groupIds = enrollments.Select(e => e.GroupId).Distinct().ToList();

        var assignScores = await _db.AssignmentSubmissions.AsNoTracking()
            .Where(s => studentIds.Contains(s.StudentId)
                        && groupIds.Contains(s.Assignment.GroupId)
                        && s.Status == SubmissionStatus.Graded
                        && s.Score.HasValue
                        && s.Assignment.MaxScore > 0)
            .Select(s => new { s.StudentId, s.Assignment.GroupId, Pct = (s.Score!.Value * 100m) / s.Assignment.MaxScore })
            .ToListAsync(ct);

        var quizScores = await _db.QuizAttempts.AsNoTracking()
            .Where(qa => studentIds.Contains(qa.StudentId)
                         && groupIds.Contains(qa.Quiz.GroupId)
                         && qa.Status == AttemptStatus.Graded
                         && qa.TotalScore.HasValue
                         && qa.Quiz.TotalPoints > 0)
            .Select(qa => new { qa.StudentId, qa.Quiz.GroupId, Pct = (qa.TotalScore!.Value * 100m) / qa.Quiz.TotalPoints })
            .ToListAsync(ct);

        var manualScores = await _db.Grades.AsNoTracking()
            .Where(g => studentIds.Contains(g.StudentId) && groupIds.Contains(g.GroupId) && g.MaxScore > 0)
            .Select(g => new { g.StudentId, g.GroupId, Pct = (g.Score * 100m) / g.MaxScore })
            .ToListAsync(ct);

        var risks = await _db.StudentRiskSnapshots.AsNoTracking()
            .Where(r => studentIds.Contains(r.StudentId))
            .OrderByDescending(r => r.ComputedAt)
            .Select(r => new { r.StudentId, r.Level })
            .ToListAsync(ct);

        var latestRiskByStudent = risks.GroupBy(r => r.StudentId).ToDictionary(g => g.Key, g => g.First().Level);

        var rows = new List<PerformanceReportRowDto>(enrollments.Count);
        foreach (var e in enrollments)
        {
            var aList = assignScores.Where(x => x.StudentId == e.StudentId && x.GroupId == e.GroupId).Select(x => x.Pct).ToList();
            var qList = quizScores.Where(x => x.StudentId == e.StudentId && x.GroupId == e.GroupId).Select(x => x.Pct).ToList();
            var mList = manualScores.Where(x => x.StudentId == e.StudentId && x.GroupId == e.GroupId).Select(x => x.Pct).ToList();

            decimal? aAvg = aList.Count > 0 ? decimal.Round(aList.Average(), 1) : null;
            decimal? qAvg = qList.Count > 0 ? decimal.Round(qList.Average(), 1) : null;
            decimal? mAvg = mList.Count > 0 ? decimal.Round(mList.Average(), 1) : null;

            var combined = aList.Concat(qList).Concat(mList).ToList();
            decimal? overall = combined.Count > 0 ? decimal.Round(combined.Average(), 1) : null;
            latestRiskByStudent.TryGetValue(e.StudentId, out var risk);

            rows.Add(new PerformanceReportRowDto(
                e.StudentId,
                e.StudentName,
                e.StudentCode,
                e.GroupId,
                e.GroupName,
                aAvg,
                qAvg,
                mAvg,
                overall,
                risk));
        }

        var withAvg = rows.Where(r => r.OverallAveragePercent.HasValue).Select(r => r.OverallAveragePercent!.Value).ToList();
        decimal? groupOverall = withAvg.Count > 0 ? decimal.Round(withAvg.Average(), 1) : null;

        return ServiceResult<PerformanceReportDto>.Success(new PerformanceReportDto
        {
            GroupId = groupId,
            GroupOverallAveragePercent = groupOverall,
            Rows = rows
        });
    }

    public async Task<ServiceResult<byte[]>> ExportPerformanceExcelAsync(int? groupId, CancellationToken ct = default)
    {
        var reportRes = await GetPerformanceReportAsync(groupId, ct);
        if (!reportRes.Succeeded)
            return ServiceResult<byte[]>.Fail(reportRes.FailureKind, reportRes.ErrorMessage ?? "Forbidden");

        var r = reportRes.Data!;
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Performance");
        var headers = new[] { "Code", "Student", "Group", "Assignments %", "Quizzes %", "Manual %", "Overall %", "Risk Level" };
        for (var c = 0; c < headers.Length; c++)
        {
            ws.Cell(1, c + 1).Value = headers[c];
            ws.Cell(1, c + 1).Style.Font.Bold = true;
        }

        for (var i = 0; i < r.Rows.Count; i++)
        {
            var x = r.Rows[i];
            var row = i + 2;
            ws.Cell(row, 1).Value = x.StudentCode;
            ws.Cell(row, 2).Value = x.StudentName;
            ws.Cell(row, 3).Value = x.GroupName;
            ws.Cell(row, 4).Value = x.AssignmentAveragePercent?.ToString("N1") ?? "-";
            ws.Cell(row, 5).Value = x.QuizAveragePercent?.ToString("N1") ?? "-";
            ws.Cell(row, 6).Value = x.ManualAveragePercent?.ToString("N1") ?? "-";
            ws.Cell(row, 7).Value = x.OverallAveragePercent?.ToString("N1") ?? "-";
            ws.Cell(row, 8).Value = x.LatestRiskLevel?.ToString() ?? "-";
        }
        ws.Columns().AdjustToContents();

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ServiceResult<byte[]>.Success(ms.ToArray());
    }

    public async Task<IReadOnlyList<LookupOptionDto>> GetAccessibleGroupOptionsAsync(CancellationToken ct = default)
    {
        if (!_currentUser.IsAuthenticated) return Array.Empty<LookupOptionDto>();

        var query = _db.Groups.AsNoTracking().Where(g => g.IsActive);
        if (_currentUser.IsInRole(nameof(RoleName.Teacher)) && _currentUser.TeacherId.HasValue)
        {
            var tid = _currentUser.TeacherId.Value;
            query = query.Where(g => g.TeacherId == tid);
        }

        return await query
            .OrderBy(g => g.Name)
            .Select(g => new LookupOptionDto(g.Id, $"{g.Name} ({g.Course.Name})"))
            .ToListAsync(ct);
    }

    private async Task<bool> CanAccessFinancialReportsAsync(CancellationToken ct)
    {
        if (!_currentUser.IsAuthenticated) return false;
        if (_currentUser.IsInRole(nameof(RoleName.Admin))) return true;
        if (_currentUser.IsInRole(nameof(RoleName.Assistant)))
            return await _ownership.HasAssistantPermissionAsync("CanViewReports", ct);
        return false;
    }

    private async Task<ServiceResult> ValidateAcademicReportAccessAsync(int? groupId, CancellationToken ct)
    {
        if (!_currentUser.IsAuthenticated) return ServiceResult.Forbidden();

        if (_currentUser.IsInRole(nameof(RoleName.Admin)))
        {
            return ServiceResult.Success();
        }

        if (_currentUser.IsInRole(nameof(RoleName.Teacher)))
        {
            if (groupId.HasValue && !await _ownership.CanAccessGroupAsync(groupId.Value, ct))
                return ServiceResult.Forbidden();
            return ServiceResult.Success();
        }

        if (_currentUser.IsInRole(nameof(RoleName.Assistant)))
        {
            var allowed = await _ownership.HasAssistantPermissionAsync("CanViewReports", ct);
            return allowed ? ServiceResult.Success() : ServiceResult.Forbidden();
        }

        return ServiceResult.Forbidden();
    }
}
