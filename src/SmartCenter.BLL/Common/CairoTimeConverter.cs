using Microsoft.EntityFrameworkCore.Storage;
using SmartCenter.DAL.Data;

namespace SmartCenter.BLL.Common;

public static class CairoTimeConverter
{
    public static readonly TimeZoneInfo CairoTimeZone = ResolveCairoTimeZone();

    private static TimeZoneInfo ResolveCairoTimeZone()
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById("Egypt Standard Time"); }
        catch
        {
            try { return TimeZoneInfo.FindSystemTimeZoneById("Africa/Cairo"); }
            catch { return TimeZoneInfo.Utc; }
        }
    }

    public static DateTime ToCairo(DateTime utcDateTime)
    {
        var utc = utcDateTime.Kind == DateTimeKind.Utc
            ? utcDateTime
            : DateTime.SpecifyKind(utcDateTime, DateTimeKind.Utc);
        return TimeZoneInfo.ConvertTimeFromUtc(utc, CairoTimeZone);
    }

    public static DateTime ToUtc(DateTime cairoDateTime)
    {
        var unspecified = DateTime.SpecifyKind(cairoDateTime, DateTimeKind.Unspecified);
        return TimeZoneInfo.ConvertTimeToUtc(unspecified, CairoTimeZone);
    }

    public static DateTime ToUtc(DateTime cairoDate, TimeSpan timeOfDay)
    {
        return ToUtc(cairoDate.Date.Add(timeOfDay));
    }

    /// <summary>
    /// Egyptian educational center week starts on Saturday (index 0) and ends on Friday (index 6).
    /// </summary>
    public static int GetSaturdayWeekDayIndex(DayOfWeek dayOfWeek) => ((int)dayOfWeek + 1) % 7;

    public static DateTime GetCairoWeekStartSaturday(DateTime cairoDate)
    {
        var offset = GetSaturdayWeekDayIndex(cairoDate.DayOfWeek);
        return cairoDate.Date.AddDays(-offset);
    }
}

internal static class TransactionHelper
{
    public static async Task<IDbContextTransaction?> BeginIfRelationalAsync(
        ApplicationDbContext db,
        CancellationToken ct = default)
    {
        var isInMemory = string.Equals(
            db.Database.ProviderName,
            "Microsoft.EntityFrameworkCore.InMemory",
            StringComparison.Ordinal);

        return isInMemory ? null : await db.Database.BeginTransactionAsync(ct);
    }
}
