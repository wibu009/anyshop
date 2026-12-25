using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Configuration.Contracts;

/// <summary>Which day a moment belongs to in this shop (rule 10.5).</summary>
public sealed record BusinessCalendar(TimeZoneInfo Zone, int DayStartHour)
{
    /// <summary>All clocks change by whole quarters of an hour.</summary>
    private static readonly TimeSpan Step = TimeSpan.FromMinutes(15);

    public static async Task<BusinessCalendar> LoadAsync(ISettings settings, CancellationToken ct) => new(
        TimeZoneInfo.FindSystemTimeZoneById(await settings.GetAsync(ShopFormat.TimeZone, ct)), (int)await settings.GetAsync(ShopFormat.DayStart, ct));

    public DateOnly DayOf(DateTimeOffset moment) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(moment, Zone).DateTime.AddHours(-DayStartHour));

    /// <summary>What a calendar on the wall shows. A box does not know when this shop begins its day.</summary>
    public DateOnly DateOf(DateTimeOffset moment) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(moment, Zone).DateTime);

    /// <summary>The first moment of a day. The end of a day is the start of the next one.</summary>
    public DateTimeOffset StartOf(DateOnly day)
    {
        var local = day.ToDateTime(new TimeOnly(DayStartHour, 0));
        var start = new DateTimeOffset(local, Zone.GetUtcOffset(local)).ToUniversalTime();
        // When the clocks change, this hour can be missing or happen twice. The first moment that belongs to the day counts.
        while (DayOf(start) < day)
        {
            start = start.Add(Step);
        }

        while (DayOf(start - Step) >= day)
        {
            start = start.Subtract(Step);
        }

        return start;
    }

    /// <summary>The last second of the business day that is some days after a moment, such as the end of the time to return goods (rule 7.8).</summary>
    public DateTimeOffset EndAfter(DateTimeOffset moment, int days) => StartOf(DayOf(moment).AddDays(days + 1)).AddSeconds(-1);
}

/// <summary>The days of a report, both included.</summary>
public sealed record ReportPeriod(DateOnly From, DateOnly To, DateOnly Today, DateTimeOffset Start, DateTimeOffset End)
{
    private const int MostDays = 366;

    /// <summary>For days that somebody checked before.</summary>
    public static ReportPeriod Of(BusinessCalendar calendar, DateOnly from, DateOnly to, DateOnly today) =>
        new(from, to, today, calendar.StartOf(from), calendar.StartOf(to.AddDays(1)));

    /// <returns>Null if the days make no sense.</returns>
    public static ReportPeriod? Create(BusinessCalendar calendar, DateOnly? from, DateOnly? to, DateTimeOffset now)
    {
        var today = calendar.DayOf(now);
        var (first, last) = (from ?? today, to ?? from ?? today);
        return first > last || last.DayNumber - first.DayNumber >= MostDays || first.Year < 2000 || last.Year > 2200 ? null
            : Of(calendar, first, last, today);
    }
}

public static class ReportErrors
{
    public static readonly Error WrongPeriod = Error.InvalidField("from", "Choose a first and a last day, at most 366 days apart.");
}
