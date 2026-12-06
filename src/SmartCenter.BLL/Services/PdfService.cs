using System.Globalization;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;
using SmartCenter.BLL.Interfaces;
using SmartCenter.DAL.Data;
using SmartCenter.DAL.Enums;

namespace SmartCenter.BLL.Services;

// ═══════════ HANDOFF ═══════════════════════════════════════════════════════
// Task:        T2.5 + T3.2 | Owner: Finance + Reports | Status: DONE
// What exists: PdfService implementing GeneratePaymentReceiptAsync (T2.5) and
//              GenerateStudentProgressReportAsync + Financial/Attendance/Performance
//              report PDFs via QuestPDF Community (T3.2, FR42, FR43).
// Depends on:  T2.1 (entities, IOwnershipService, IPdfService interface)
// ═══════════════════════════════════════════════════════════════════════════
public class PdfService : IPdfService
{
    private readonly ApplicationDbContext _db;
    private readonly IOwnershipService _ownership;

    static PdfService()
    {
        // Verified compliant under QuestPDF Community License (T1.4 tech-stack.md)
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public PdfService(ApplicationDbContext db, IOwnershipService ownership)
    {
        _db = db;
        _ownership = ownership;
    }

    public async Task<byte[]> GeneratePaymentReceiptAsync(int paymentId, CancellationToken ct = default)
    {
        if (!await _ownership.CanAccessPaymentAsync(paymentId, ct))
            throw new UnauthorizedAccessException("Access denied to payment receipt.");

        var payment = await _db.Payments.AsNoTracking()
            .Where(p => p.Id == paymentId)
            .Include(p => p.Installment)
            .Include(p => p.Subscription)
                .ThenInclude(s => s.Student)
            .Include(p => p.Subscription)
                .ThenInclude(s => s.Group)
                    .ThenInclude(g => g.Course)
            .Include(p => p.Subscription)
                .ThenInclude(s => s.Plan)
            .FirstOrDefaultAsync(ct);

        if (payment == null)
            throw new KeyNotFoundException($"Payment #{paymentId} was not found.");

        if (payment.Status != PaymentStatus.Completed)
            throw new InvalidOperationException("Receipts can only be generated for completed payments.");

        var center = await _db.Centers.AsNoTracking().FirstOrDefaultAsync(ct);
        var centerName = center?.Name ?? "Smart Educational Center";
        var currency = center?.CurrencyLabel ?? "EGP";
        var contactPhone = center?.ContactPhone ?? string.Empty;
        var contactEmail = center?.ContactEmail ?? string.Empty;
        var address = center?.Address ?? string.Empty;

        var receiptNo = string.IsNullOrWhiteSpace(payment.ReceiptNumber)
            ? $"REC-{payment.Id:D6}"
            : payment.ReceiptNumber;

        var paidAtCairo = CairoTimeConverter.ToCairo(payment.PaidAt);
        var totalPaidSum = await _db.Payments.AsNoTracking()
            .Where(p => p.SubscriptionId == payment.SubscriptionId && p.Status == PaymentStatus.Completed)
            .SumAsync(p => (decimal?)p.Amount, ct) ?? 0m;
        var totalPaid = decimal.Round(totalPaidSum, 2, MidpointRounding.AwayFromZero);

        var remaining = decimal.Round(
            Math.Max(0m, payment.Subscription.NetAmount - totalPaid),
            2,
            MidpointRounding.AwayFromZero);

        var doc = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A5);
                page.Margin(24);
                page.DefaultTextStyle(x => x.FontSize(10).FontColor(Colors.Grey.Darken4));

                page.Header().Column(col =>
                {
                    col.Item().Row(row =>
                    {
                        row.RelativeItem().Column(left =>
                        {
                            left.Item().Text(centerName).Bold().FontSize(16).FontColor(Colors.Blue.Darken3);
                            if (!string.IsNullOrWhiteSpace(address))
                                left.Item().Text(address).FontSize(8).FontColor(Colors.Grey.Darken1);
                            if (!string.IsNullOrWhiteSpace(contactPhone) || !string.IsNullOrWhiteSpace(contactEmail))
                                left.Item().Text($"{contactPhone}  {contactEmail}".Trim()).FontSize(8).FontColor(Colors.Grey.Darken1);
                        });

                        row.ConstantItem(150).AlignRight().Column(right =>
                        {
                            right.Item().Text("PAYMENT RECEIPT").Bold().FontSize(13).FontColor(Colors.Teal.Darken3);
                            right.Item().Text($"No: {receiptNo}").SemiBold().FontSize(9);
                            right.Item().Text($"Date: {paidAtCairo.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)} (Cairo)").FontSize(8);
                        });
                    });

                    col.Item().PaddingTop(8).LineHorizontal(1).LineColor(Colors.Grey.Lighten2);
                });

                page.Content().PaddingVertical(14).Column(col =>
                {
                    col.Spacing(10);

                    col.Item().Background(Colors.Grey.Lighten4).Padding(10).Column(info =>
                    {
                        info.Spacing(4);
                        info.Item().Text(t =>
                        {
                            t.Span("Student: ").SemiBold();
                            t.Span($"{payment.Subscription.Student.FullName} ({payment.Subscription.Student.StudentCode})");
                        });
                        info.Item().Text(t =>
                        {
                            t.Span("Course / Group: ").SemiBold();
                            t.Span($"{payment.Subscription.Group.Course.Name} - {payment.Subscription.Group.Name}");
                        });
                        info.Item().Text(t =>
                        {
                            t.Span("Subscription Plan: ").SemiBold();
                            t.Span($"{payment.Subscription.Plan.Name} ({payment.Subscription.Plan.BillingMode})");
                        });
                        info.Item().Text(t =>
                        {
                            t.Span("Payment Method: ").SemiBold();
                            t.Span(payment.Method.ToString());
                        });
                        if (payment.Installment != null)
                        {
                            var dueCairo = CairoTimeConverter.ToCairo(payment.Installment.DueDate);
                            info.Item().Text(t =>
                            {
                                t.Span("Installment Due: ").SemiBold();
                                t.Span(dueCairo.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                            });
                        }
                    });

                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.RelativeColumn(3);
                            columns.RelativeColumn(2);
                        });

                        table.Header(header =>
                        {
                            header.Cell().Background(Colors.Blue.Darken3).Padding(6).Text("Description").FontColor(Colors.White).SemiBold();
                            header.Cell().Background(Colors.Blue.Darken3).Padding(6).AlignRight().Text("Amount").FontColor(Colors.White).SemiBold();
                        });

                        void AddRow(string label, decimal amount, bool highlight = false)
                        {
                            var bg = highlight ? Colors.Teal.Lighten5 : Colors.White;
                            var cell1 = table.Cell().Background(bg).BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(6);
                            var cell2 = table.Cell().Background(bg).BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(6).AlignRight();
                            if (highlight)
                            {
                                cell1.Text(label).Bold();
                                cell2.Text($"{currency} {amount:N2}").Bold().FontColor(Colors.Teal.Darken3);
                            }
                            else
                            {
                                cell1.Text(label);
                                cell2.Text($"{currency} {amount:N2}");
                            }
                        }

                        AddRow("Amount Paid (This Receipt)", payment.Amount, highlight: true);
                        AddRow("Subscription Net Amount", payment.Subscription.NetAmount);
                        AddRow("Total Paid to Date", totalPaid);
                        AddRow("Remaining Balance", remaining);
                    });

                    if (!string.IsNullOrWhiteSpace(payment.Notes))
                    {
                        col.Item().Text(t =>
                        {
                            t.Span("Notes: ").SemiBold();
                            t.Span(payment.Notes);
                        });
                    }
                });

                page.Footer().AlignCenter().Text(t =>
                {
                    t.Span($"Thank you - {centerName} | Official Electronic Receipt").FontSize(8).FontColor(Colors.Grey.Darken1);
                });
            });
        });

        return doc.GeneratePdf();
    }

    public async Task<byte[]> GenerateStudentProgressReportAsync(int studentId, CancellationToken ct = default)
    {
        if (!await _ownership.CanAccessStudentAsync(studentId, ct))
            throw new UnauthorizedAccessException("Access denied to student progress report.");

        var student = await _db.Students.AsNoTracking()
            .Where(s => s.Id == studentId && !s.IsDeleted)
            .Select(s => new { s.Id, s.FullName, s.StudentCode, s.GradeLevel, s.Phone })
            .FirstOrDefaultAsync(ct);

        if (student == null)
            throw new KeyNotFoundException($"Student #{studentId} was not found.");

        var center = await _db.Centers.AsNoTracking().FirstOrDefaultAsync(ct);
        var centerName = center?.Name ?? "Smart Educational Center";
        var currency = center?.CurrencyLabel ?? "EGP";
        var generatedCairo = CairoTimeConverter.ToCairo(DateTime.UtcNow);

        var enrollments = await _db.Enrollments.AsNoTracking()
            .Where(e => e.StudentId == studentId && e.Status == EnrollmentStatus.Active)
            .Select(e => $"{e.Group.Name} ({e.Group.Course.Name} - {e.Group.Teacher.FullName})")
            .ToListAsync(ct);

        var attendances = await _db.Attendances.AsNoTracking()
            .Where(a => a.StudentId == studentId)
            .Select(a => a.Status)
            .ToListAsync(ct);

        var attTotal = attendances.Count;
        var attPresent = attendances.Count(x => x == AttendanceStatus.Present);
        var attLate = attendances.Count(x => x == AttendanceStatus.Late);
        var attAbsent = attendances.Count(x => x == AttendanceStatus.Absent);
        var attExcused = attendances.Count(x => x == AttendanceStatus.Excused);
        var attRate = attTotal > 0 ? decimal.Round(((attPresent + attLate) * 100m) / attTotal, 1) : 100m;

        var assignGrades = await _db.AssignmentSubmissions.AsNoTracking()
            .Where(s => s.StudentId == studentId && s.Status == SubmissionStatus.Graded && s.Score.HasValue)
            .OrderByDescending(s => s.GradedAt)
            .Take(15)
            .Select(s => new
            {
                Source = "Assignment",
                s.Assignment.Title,
                GroupName = s.Assignment.Group.Name,
                Score = s.Score!.Value,
                Max = s.Assignment.MaxScore,
                Notes = s.Feedback,
                DateUtc = s.GradedAt ?? s.CreatedAt
            })
            .ToListAsync(ct);

        var quizGrades = await _db.QuizAttempts.AsNoTracking()
            .Where(qa => qa.StudentId == studentId && qa.Status == AttemptStatus.Graded && qa.TotalScore.HasValue)
            .OrderByDescending(qa => qa.SubmittedAt)
            .Take(15)
            .Select(qa => new
            {
                Source = qa.Quiz.Type.ToString(),
                qa.Quiz.Title,
                GroupName = qa.Quiz.Group.Name,
                Score = qa.TotalScore!.Value,
                Max = qa.Quiz.TotalPoints,
                Notes = (string?)null,
                DateUtc = qa.SubmittedAt ?? qa.StartedAt
            })
            .ToListAsync(ct);

        var manualGrades = await _db.Grades.AsNoTracking()
            .Where(g => g.StudentId == studentId)
            .OrderByDescending(g => g.CreatedAt)
            .Take(15)
            .Select(g => new
            {
                Source = "Manual",
                g.Title,
                GroupName = g.Group.Name,
                g.Score,
                Max = g.MaxScore,
                g.Notes,
                DateUtc = g.CreatedAt
            })
            .ToListAsync(ct);

        var allGrades = assignGrades
            .Concat(quizGrades)
            .Concat(manualGrades)
            .OrderByDescending(x => x.DateUtc)
            .Take(25)
            .ToList();

        var subs = await _db.Subscriptions.AsNoTracking()
            .Where(s => s.StudentId == studentId && s.Status != SubscriptionStatus.Cancelled)
            .Select(s => new
            {
                s.NetAmount,
                Paid = s.Payments.Where(p => p.Status == PaymentStatus.Completed).Sum(p => (decimal?)p.Amount) ?? 0m
            })
            .ToListAsync(ct);

        var totalNet = decimal.Round(subs.Sum(s => s.NetAmount), 2);
        var totalPaid = decimal.Round(subs.Sum(s => s.Paid), 2);
        var remaining = decimal.Round(Math.Max(0m, totalNet - totalPaid), 2);

        var doc = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(28);
                page.DefaultTextStyle(x => x.FontSize(9.5f).FontColor(Colors.Grey.Darken4));

                page.Header().Column(col =>
                {
                    col.Item().Row(row =>
                    {
                        row.RelativeItem().Column(left =>
                        {
                            left.Item().Text(centerName).Bold().FontSize(16).FontColor(Colors.Blue.Darken3);
                            left.Item().Text("Official Student Progress Report").FontSize(11).SemiBold().FontColor(Colors.Teal.Darken3);
                        });
                        row.ConstantItem(170).AlignRight().Column(right =>
                        {
                            right.Item().Text($"Generated: {generatedCairo:yyyy-MM-dd HH:mm} (Cairo)").FontSize(8.5f);
                            right.Item().Text($"Code: {student.StudentCode}").SemiBold().FontSize(9);
                        });
                    });
                    col.Item().PaddingTop(6).LineHorizontal(1).LineColor(Colors.Grey.Lighten2);
                });

                page.Content().PaddingVertical(12).Column(col =>
                {
                    col.Spacing(10);

                    col.Item().Background(Colors.Grey.Lighten4).Padding(10).Column(info =>
                    {
                        info.Spacing(3);
                        info.Item().Text(t => { t.Span("Student: ").SemiBold(); t.Span($"{student.FullName} ({student.StudentCode})"); });
                        if (!string.IsNullOrWhiteSpace(student.GradeLevel))
                            info.Item().Text(t => { t.Span("Grade Level: ").SemiBold(); t.Span(student.GradeLevel); });
                        info.Item().Text(t =>
                        {
                            t.Span("Active Groups: ").SemiBold();
                            t.Span(enrollments.Count > 0 ? string.Join(" | ", enrollments) : "None");
                        });
                    });

                    col.Item().Text("Attendance Summary").Bold().FontSize(11).FontColor(Colors.Blue.Darken3);
                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(c =>
                        {
                            c.RelativeColumn();
                            c.RelativeColumn();
                            c.RelativeColumn();
                            c.RelativeColumn();
                            c.RelativeColumn();
                            c.RelativeColumn();
                        });

                        void HeaderCell(string txt) => table.Cell().Background(Colors.Blue.Darken3).Padding(5).Text(txt).FontColor(Colors.White).SemiBold();
                        HeaderCell("Sessions");
                        HeaderCell("Present");
                        HeaderCell("Late");
                        HeaderCell("Absent");
                        HeaderCell("Excused");
                        HeaderCell("Rate %");

                        void ValCell(string txt) => table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(5).Text(txt);
                        ValCell(attTotal.ToString(CultureInfo.InvariantCulture));
                        ValCell(attPresent.ToString(CultureInfo.InvariantCulture));
                        ValCell(attLate.ToString(CultureInfo.InvariantCulture));
                        ValCell(attAbsent.ToString(CultureInfo.InvariantCulture));
                        ValCell(attExcused.ToString(CultureInfo.InvariantCulture));
                        ValCell($"{attRate:N1}%");
                    });

                    col.Item().Text("Academic Grades & Teacher Notes").Bold().FontSize(11).FontColor(Colors.Blue.Darken3);
                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(c =>
                        {
                            c.RelativeColumn(1.2f);
                            c.RelativeColumn(2.5f);
                            c.RelativeColumn(2f);
                            c.RelativeColumn(1.4f);
                            c.RelativeColumn(2.4f);
                        });

                        table.Header(h =>
                        {
                            h.Cell().Background(Colors.Blue.Darken3).Padding(5).Text("Type").FontColor(Colors.White).SemiBold();
                            h.Cell().Background(Colors.Blue.Darken3).Padding(5).Text("Assessment").FontColor(Colors.White).SemiBold();
                            h.Cell().Background(Colors.Blue.Darken3).Padding(5).Text("Group").FontColor(Colors.White).SemiBold();
                            h.Cell().Background(Colors.Blue.Darken3).Padding(5).AlignRight().Text("Score").FontColor(Colors.White).SemiBold();
                            h.Cell().Background(Colors.Blue.Darken3).Padding(5).Text("Notes / Feedback").FontColor(Colors.White).SemiBold();
                        });

                        if (allGrades.Count == 0)
                        {
                            table.Cell().ColumnSpan(5).Padding(8).Text("No graded assessments recorded yet.").FontColor(Colors.Grey.Darken1);
                        }
                        else
                        {
                            foreach (var g in allGrades)
                            {
                                table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(5).Text(g.Source);
                                table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(5).Text(g.Title);
                                table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(5).Text(g.GroupName);
                                table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(5).AlignRight().Text($"{g.Score:N2} / {g.Max:N2}");
                                table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(5).Text(g.Notes ?? "-");
                            }
                        }
                    });

                    col.Item().Text("Tuition Financial Summary").Bold().FontSize(11).FontColor(Colors.Blue.Darken3);
                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(c => { c.RelativeColumn(); c.RelativeColumn(); c.RelativeColumn(); });
                        table.Header(h =>
                        {
                            h.Cell().Background(Colors.Teal.Darken3).Padding(5).Text($"Total Net ({currency})").FontColor(Colors.White).SemiBold();
                            h.Cell().Background(Colors.Teal.Darken3).Padding(5).Text($"Total Paid ({currency})").FontColor(Colors.White).SemiBold();
                            h.Cell().Background(Colors.Teal.Darken3).Padding(5).Text($"Remaining ({currency})").FontColor(Colors.White).SemiBold();
                        });
                        table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(5).Text($"{totalNet:N2}");
                        table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(5).Text($"{totalPaid:N2}");
                        table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(5).Text($"{remaining:N2}").Bold();
                    });
                });

                page.Footer().AlignCenter().Text($"{centerName} — Confidential Parent Progress Report").FontSize(8).FontColor(Colors.Grey.Darken1);
            });
        });

        return doc.GeneratePdf();
    }

    public async Task<byte[]> GenerateFinancialReportPdfAsync(FinancialReportDto report, CancellationToken ct = default)
    {
        var centerName = await _db.Centers.AsNoTracking().Select(c => c.Name).FirstOrDefaultAsync(ct) ?? "Smart Educational Center";
        var doc = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(24);
                page.DefaultTextStyle(x => x.FontSize(9));

                page.Header().Column(col =>
                {
                    col.Item().Text($"{centerName} — Financial Report").Bold().FontSize(14).FontColor(Colors.Blue.Darken3);
                    col.Item().Text($"Period: {report.FromDateCairo:yyyy-MM-dd} to {report.ToDateCairo:yyyy-MM-dd} | Currency: {report.CurrencyLabel}").FontSize(8.5f);
                    col.Item().PaddingTop(4).LineHorizontal(1).LineColor(Colors.Grey.Lighten2);
                });

                page.Content().PaddingVertical(10).Column(col =>
                {
                    col.Spacing(8);
                    col.Item().Background(Colors.Grey.Lighten4).Padding(8).Row(r =>
                    {
                        r.RelativeItem().Text($"Collected: {report.CurrencyLabel} {report.TotalCollected:N2}").SemiBold();
                        r.RelativeItem().Text($"Expenses: {report.CurrencyLabel} {report.TotalExpenses:N2}").SemiBold();
                        r.RelativeItem().Text($"Net P&L: {report.CurrencyLabel} {report.NetProfitOrLoss:N2}").Bold();
                        r.RelativeItem().Text($"Overdue: {report.CurrencyLabel} {report.TotalOverdue:N2}").FontColor(Colors.Red.Darken2).SemiBold();
                    });

                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(c =>
                        {
                            c.RelativeColumn(1.5f);
                            c.RelativeColumn(2f);
                            c.RelativeColumn(2f);
                            c.RelativeColumn(1.2f);
                            c.RelativeColumn(1f);
                            c.RelativeColumn(1.4f);
                        });
                        table.Header(h =>
                        {
                            h.Cell().Background(Colors.Blue.Darken3).Padding(4).Text("Receipt").FontColor(Colors.White).SemiBold();
                            h.Cell().Background(Colors.Blue.Darken3).Padding(4).Text("Student").FontColor(Colors.White).SemiBold();
                            h.Cell().Background(Colors.Blue.Darken3).Padding(4).Text("Group").FontColor(Colors.White).SemiBold();
                            h.Cell().Background(Colors.Blue.Darken3).Padding(4).AlignRight().Text("Amount").FontColor(Colors.White).SemiBold();
                            h.Cell().Background(Colors.Blue.Darken3).Padding(4).Text("Status").FontColor(Colors.White).SemiBold();
                            h.Cell().Background(Colors.Blue.Darken3).Padding(4).Text("Date (Cairo)").FontColor(Colors.White).SemiBold();
                        });

                        foreach (var p in report.Payments.Take(200))
                        {
                            table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(4).Text(p.ReceiptNumber);
                            table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(4).Text(p.StudentName);
                            table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(4).Text(p.GroupName);
                            table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(4).AlignRight().Text($"{p.Amount:N2}");
                            table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(4).Text(p.Status.ToString());
                            table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(4).Text(CairoTimeConverter.ToCairo(p.PaidAtUtc).ToString("yyyy-MM-dd"));
                        }
                    });
                });
            });
        });
        return doc.GeneratePdf();
    }

    public async Task<byte[]> GenerateAttendanceReportPdfAsync(AttendanceReportDto report, CancellationToken ct = default)
    {
        var centerName = await _db.Centers.AsNoTracking().Select(c => c.Name).FirstOrDefaultAsync(ct) ?? "Smart Educational Center";
        var doc = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(24);
                page.DefaultTextStyle(x => x.FontSize(9));

                page.Header().Column(col =>
                {
                    col.Item().Text($"{centerName} — Attendance Report").Bold().FontSize(14).FontColor(Colors.Blue.Darken3);
                    col.Item().Text($"Period: {report.FromDateCairo:yyyy-MM-dd} to {report.ToDateCairo:yyyy-MM-dd} | Overall Rate: {report.OverallAttendanceRatePercent:N1}%").FontSize(8.5f);
                    col.Item().PaddingTop(4).LineHorizontal(1).LineColor(Colors.Grey.Lighten2);
                });

                page.Content().PaddingVertical(10).Table(table =>
                {
                    table.ColumnsDefinition(c =>
                    {
                        c.RelativeColumn(1.1f);
                        c.RelativeColumn(2.2f);
                        c.RelativeColumn(2.2f);
                        c.RelativeColumn(0.8f);
                        c.RelativeColumn(0.8f);
                        c.RelativeColumn(0.8f);
                        c.RelativeColumn(1f);
                    });
                    table.Header(h =>
                    {
                        h.Cell().Background(Colors.Blue.Darken3).Padding(4).Text("Code").FontColor(Colors.White).SemiBold();
                        h.Cell().Background(Colors.Blue.Darken3).Padding(4).Text("Student").FontColor(Colors.White).SemiBold();
                        h.Cell().Background(Colors.Blue.Darken3).Padding(4).Text("Group").FontColor(Colors.White).SemiBold();
                        h.Cell().Background(Colors.Blue.Darken3).Padding(4).Text("Pres").FontColor(Colors.White).SemiBold();
                        h.Cell().Background(Colors.Blue.Darken3).Padding(4).Text("Late").FontColor(Colors.White).SemiBold();
                        h.Cell().Background(Colors.Blue.Darken3).Padding(4).Text("Abs").FontColor(Colors.White).SemiBold();
                        h.Cell().Background(Colors.Blue.Darken3).Padding(4).AlignRight().Text("Rate %").FontColor(Colors.White).SemiBold();
                    });

                    foreach (var r in report.Rows.Take(250))
                    {
                        table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(4).Text(r.StudentCode);
                        table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(4).Text(r.StudentName);
                        table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(4).Text(r.GroupName);
                        table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(4).Text(r.PresentCount.ToString());
                        table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(4).Text(r.LateCount.ToString());
                        table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(4).Text(r.AbsentCount.ToString());
                        table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(4).AlignRight().Text($"{r.AttendanceRatePercent:N1}%");
                    }
                });
            });
        });
        return doc.GeneratePdf();
    }

    public async Task<byte[]> GeneratePerformanceReportPdfAsync(PerformanceReportDto report, CancellationToken ct = default)
    {
        var centerName = await _db.Centers.AsNoTracking().Select(c => c.Name).FirstOrDefaultAsync(ct) ?? "Smart Educational Center";
        var doc = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(24);
                page.DefaultTextStyle(x => x.FontSize(9));

                page.Header().Column(col =>
                {
                    col.Item().Text($"{centerName} — Academic Performance Report").Bold().FontSize(14).FontColor(Colors.Blue.Darken3);
                    col.Item().Text($"Overall Average: {(report.GroupOverallAveragePercent.HasValue ? $"{report.GroupOverallAveragePercent:N1}%" : "-")}").FontSize(8.5f);
                    col.Item().PaddingTop(4).LineHorizontal(1).LineColor(Colors.Grey.Lighten2);
                });

                page.Content().PaddingVertical(10).Table(table =>
                {
                    table.ColumnsDefinition(c =>
                    {
                        c.RelativeColumn(1.1f);
                        c.RelativeColumn(2.1f);
                        c.RelativeColumn(2f);
                        c.RelativeColumn(1f);
                        c.RelativeColumn(1f);
                        c.RelativeColumn(1f);
                        c.RelativeColumn(1f);
                    });
                    table.Header(h =>
                    {
                        h.Cell().Background(Colors.Blue.Darken3).Padding(4).Text("Code").FontColor(Colors.White).SemiBold();
                        h.Cell().Background(Colors.Blue.Darken3).Padding(4).Text("Student").FontColor(Colors.White).SemiBold();
                        h.Cell().Background(Colors.Blue.Darken3).Padding(4).Text("Group").FontColor(Colors.White).SemiBold();
                        h.Cell().Background(Colors.Blue.Darken3).Padding(4).AlignRight().Text("Assign %").FontColor(Colors.White).SemiBold();
                        h.Cell().Background(Colors.Blue.Darken3).Padding(4).AlignRight().Text("Quiz %").FontColor(Colors.White).SemiBold();
                        h.Cell().Background(Colors.Blue.Darken3).Padding(4).AlignRight().Text("Overall %").FontColor(Colors.White).SemiBold();
                        h.Cell().Background(Colors.Blue.Darken3).Padding(4).Text("Risk").FontColor(Colors.White).SemiBold();
                    });

                    foreach (var r in report.Rows.Take(250))
                    {
                        table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(4).Text(r.StudentCode);
                        table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(4).Text(r.StudentName);
                        table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(4).Text(r.GroupName);
                        table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(4).AlignRight().Text(r.AssignmentAveragePercent?.ToString("N1") ?? "-");
                        table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(4).AlignRight().Text(r.QuizAveragePercent?.ToString("N1") ?? "-");
                        table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(4).AlignRight().Text(r.OverallAveragePercent?.ToString("N1") ?? "-");
                        table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(4).Text(r.LatestRiskLevel?.ToString() ?? "-");
                    }
                });
            });
        });
        return doc.GeneratePdf();
    }
}
