using System.Globalization;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Interfaces;
using SmartCenter.DAL.Data;
using SmartCenter.DAL.Enums;

namespace SmartCenter.BLL.Services;

// ═══════════ HANDOFF ═══════════════════════════════════════════════════════
// Task:        T2.5 | Owner: Finance Core | Status: IN-PROGRESS
// What exists: PdfService implementing IPdfService.GeneratePaymentReceiptAsync
//              via QuestPDF Community (FR31) with ownership verification (BR-07),
//              Cairo time conversion (D-17), and center currency/branding.
// What is left:// TODO(T3.2): implement GenerateStudentProgressReportAsync
// Depends on:  T2.1 (entities, IOwnershipService, IPdfService interface)
// Used by:     PaymentsController (T2.5), T3.1 (Parent), T3.2 (Reports)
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

    public Task<byte[]> GenerateStudentProgressReportAsync(int studentId, CancellationToken ct = default)
    {
        // TODO(T3.2): implement student progress report PDF
        throw new NotSupportedException("Student progress report PDF is scheduled for T3.2.");
    }
}
