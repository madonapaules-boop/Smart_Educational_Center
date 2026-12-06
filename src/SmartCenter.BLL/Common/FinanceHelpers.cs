using Microsoft.EntityFrameworkCore;
using SmartCenter.BLL.Common;
using SmartCenter.DAL.Data;
using SmartCenter.DAL.Entities;
using SmartCenter.DAL.Enums;

namespace SmartCenter.BLL.Common;

internal static class FinanceHelpers
{
    public static ServiceResult<decimal> ComputeNetAmount(
        decimal planAmount,
        DiscountType? discountType,
        decimal? discountValue,
        DiscountType? scholarshipType,
        decimal? scholarshipValue)
    {
        if (planAmount < 0m)
            return ServiceResult<decimal>.Validation("Plan amount cannot be negative.");

        var discountResult = ComputeDeduction("Discount", planAmount, discountType, discountValue);
        if (!discountResult.Succeeded)
            return ServiceResult<decimal>.Validation(discountResult.ErrorMessage!);

        var scholarshipResult = ComputeDeduction("Scholarship", planAmount, scholarshipType, scholarshipValue);
        if (!scholarshipResult.Succeeded)
            return ServiceResult<decimal>.Validation(scholarshipResult.ErrorMessage!);

        var net = decimal.Round(planAmount - discountResult.Data - scholarshipResult.Data, 2, MidpointRounding.AwayFromZero);
        if (net < 0m)
            return ServiceResult<decimal>.Validation("Net amount cannot be negative after discount and scholarship (BR-09).");

        return ServiceResult<decimal>.Success(net);
    }

    private static ServiceResult<decimal> ComputeDeduction(
        string label,
        decimal baseAmount,
        DiscountType? type,
        decimal? value)
    {
        if (!type.HasValue)
        {
            if (value.HasValue && value.Value != 0m)
                return ServiceResult<decimal>.Validation($"{label} type is required when a {label.ToLowerInvariant()} value is specified.");

            return ServiceResult<decimal>.Success(0m);
        }

        if (!value.HasValue || value.Value < 0m)
            return ServiceResult<decimal>.Validation($"{label} value must be zero or greater.");

        if (type.Value == DiscountType.Percentage && value.Value > 100m)
            return ServiceResult<decimal>.Validation($"{label} percentage cannot exceed 100%.");

        var deduction = type.Value == DiscountType.Percentage
            ? decimal.Round(baseAmount * value.Value / 100m, 2, MidpointRounding.AwayFromZero)
            : decimal.Round(value.Value, 2, MidpointRounding.AwayFromZero);

        return ServiceResult<decimal>.Success(deduction);
    }

    /// <summary>
    /// Recomputes Installment PaidAmount/Status and Subscription Status consistently
    /// from Completed payments (BR-08, BR-12).
    /// </summary>
    public static void RecalculateBalances(Subscription subscription, DateTime utcNow)
    {
        var todayCairo = CairoTimeConverter.ToCairo(utcNow).Date;

        var completedPayments = subscription.Payments
            .Where(p => p.Status == PaymentStatus.Completed)
            .OrderBy(p => p.PaidAt)
            .ThenBy(p => p.Id)
            .ToList();

        var totalPaid = decimal.Round(completedPayments.Sum(p => p.Amount), 2, MidpointRounding.AwayFromZero);
        var installments = subscription.Installments
            .OrderBy(i => i.DueDate)
            .ThenBy(i => i.Id)
            .ToList();

        if (installments.Count > 0)
        {
            var allocations = new decimal[installments.Count];
            var idToIndex = new Dictionary<int, int>();
            for (var idx = 0; idx < installments.Count; idx++)
            {
                if (installments[idx].Id > 0)
                    idToIndex[installments[idx].Id] = idx;
            }

            decimal unallocated = 0m;

            foreach (var p in completedPayments)
            {
                if (p.InstallmentId.HasValue && idToIndex.TryGetValue(p.InstallmentId.Value, out var instIdx))
                {
                    var inst = installments[instIdx];
                    var room = Math.Max(0m, inst.Amount - allocations[instIdx]);
                    var direct = Math.Min(p.Amount, room);
                    allocations[instIdx] += direct;
                    unallocated += p.Amount - direct;
                }
                else
                {
                    unallocated += p.Amount;
                }
            }

            for (var idx = 0; idx < installments.Count; idx++)
            {
                var inst = installments[idx];
                if (unallocated > 0m)
                {
                    var room = Math.Max(0m, inst.Amount - allocations[idx]);
                    var extra = Math.Min(unallocated, room);
                    allocations[idx] += extra;
                    unallocated -= extra;
                }

                inst.PaidAmount = decimal.Round(allocations[idx], 2, MidpointRounding.AwayFromZero);

                if (inst.PaidAmount >= inst.Amount)
                {
                    inst.Status = InstallmentStatus.Paid;
                }
                else if (CairoTimeConverter.ToCairo(inst.DueDate).Date < todayCairo)
                {
                    inst.Status = InstallmentStatus.Overdue;
                }
                else if (inst.PaidAmount > 0m)
                {
                    inst.Status = InstallmentStatus.PartiallyPaid;
                }
                else
                {
                    inst.Status = InstallmentStatus.Pending;
                }
            }
        }

        if (subscription.Status == SubscriptionStatus.Cancelled)
            return;

        var remaining = decimal.Round(subscription.NetAmount - totalPaid, 2, MidpointRounding.AwayFromZero);
        if (remaining <= 0m)
        {
            subscription.Status = SubscriptionStatus.Paid;
        }
        else if (installments.Any(i => i.Status == InstallmentStatus.Overdue))
        {
            subscription.Status = SubscriptionStatus.Overdue;
        }
        else
        {
            subscription.Status = SubscriptionStatus.Active;
        }
    }

    public static bool TryValidateRowVersion<TEntity>(
        ApplicationDbContext db,
        TEntity entity,
        byte[] currentRowVersion,
        string? providedBase64) where TEntity : class
    {
        if (currentRowVersion.Length == 0)
            return true;

        if (string.IsNullOrWhiteSpace(providedBase64))
            return false;

        byte[] providedBytes;
        try
        {
            providedBytes = Convert.FromBase64String(providedBase64);
        }
        catch (FormatException)
        {
            return false;
        }

        if (!providedBytes.SequenceEqual(currentRowVersion))
            return false;

        db.Entry(entity).Property("RowVersion").OriginalValue = providedBytes;
        return true;
    }

    public static string GenerateReceiptNumber(DateTime utcNow)
    {
        var cairoNow = CairoTimeConverter.ToCairo(utcNow);
        var suffix = Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
        return $"REC-{cairoNow:yyyyMMdd}-{suffix}";
    }
}
