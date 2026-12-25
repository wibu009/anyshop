using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Orders.Domain.Online;

namespace AnyShop.Modules.Orders.Application.Online;

/// <summary>The days on which a customer can expect the goods.</summary>
public sealed record ExpectedDays(DateOnly From, DateOnly Until);

/// <summary>Calculates them from the settings of the shop, in the days of the shop (rule 10.5).</summary>
internal sealed class DeliveryDates(ISettings settings, TimeProvider clock)
{
    public async Task<DateOnly> GetTodayAsync(CancellationToken ct) => (await BusinessCalendar.LoadAsync(settings, ct)).DayOf(clock.GetUtcNow());

    /// <summary>For goods that the shop still has to prepare.</summary>
    /// <param name="goodsCome">When they come into the shop, if they are not there yet.</param>
    public async Task<ExpectedDays> ForOrderAsync(DeliveryMethod delivery, CancellationToken ct, DateOnly? goodsCome = null)
    {
        var ready = await AfterAsync(await StartAsync(goodsCome, ct), WebShop.DaysToPrepare, ct);
        return delivery == DeliveryMethod.Pickup ? new ExpectedDays(ready, ready) : await OnTheWayAsync(ready, ct);
    }

    /// <summary>For goods that the shop still has to prepare, and a carrier that knows its own days.</summary>
    /// <param name="arriveOn">When they would arrive if they left today.</param>
    public async Task<ExpectedDays> ForCarrierAsync(DateOnly arriveOn, CancellationToken ct, DateOnly? goodsCome = null)
    {
        var today = await GetTodayAsync(ct);
        var ready = await AfterAsync(await StartAsync(goodsCome, ct), WebShop.DaysToPrepare, ct);
        var day = arriveOn.AddDays(ready.DayNumber - today.DayNumber);
        return day < ready ? new ExpectedDays(ready, ready) : new ExpectedDays(day, day);
    }

    private async Task<DateOnly> StartAsync(DateOnly? goodsCome, CancellationToken ct) => await GetTodayAsync(ct) is var today && goodsCome > today ? goodsCome.Value : today;

    /// <summary>For goods that leave now.</summary>
    /// <param name="isOwn">Somebody of the shop brings them, which happens on the same day.</param>
    public async Task<ExpectedDays> ForShipmentAsync(bool isOwn, CancellationToken ct)
    {
        var today = await GetTodayAsync(ct);
        return isOwn ? new ExpectedDays(today, today) : await OnTheWayAsync(today, ct);
    }

    private async Task<ExpectedDays> OnTheWayAsync(DateOnly start, CancellationToken ct)
    {
        var (from, until) = (await AfterAsync(start, WebShop.FewestDaysOnTheWay, ct), await AfterAsync(start, WebShop.MostDaysOnTheWay, ct));
        return new ExpectedDays(from, until < from ? from : until);
    }

    private async Task<DateOnly> AfterAsync(DateOnly day, NumberSetting setting, CancellationToken ct)
    {
        var worksOnSundays = await settings.GetAsync(WebShop.WorksOnSundays, ct);
        for (var left = (int)await settings.GetAsync(setting, ct); left > 0 || !Works(day);)
        {
            day = day.AddDays(1);
            left -= left > 0 && Works(day) ? 1 : 0;
        }

        return day;

        bool Works(DateOnly date) => worksOnSundays || date.DayOfWeek != DayOfWeek.Sunday;
    }
}
