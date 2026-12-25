using AnyShop.Common.Application.Data;
using AnyShop.Common.Domain;
using AnyShop.Modules.Identity.Contracts;

namespace AnyShop.Modules.Identity.Application.Security;

/// <summary>
/// Finds accounts that gave away much more in 24 hours than fits this shop. The measure is what the shop sells on an average
/// day, so nobody has to choose a number, and it grows with the shop.
/// </summary>
internal sealed class UnusualWork(
    IEnumerable<IAccountFigures> figures, IShopActivity shop, IActorNames names, SecurityMessages messages, ITemporaryNotes notes, IUnitOfWork unitOfWork,
    Currency currency, TimeProvider clock)
{
    private static readonly TimeSpan Window = TimeSpan.FromHours(24);

    /// <summary>Several times, and together more than this part of an average day.</summary>
    private const decimal Much = 0.2m;
    private const int Several = 3;

    public async Task LookAsync(CancellationToken ct)
    {
        var day = await shop.GetAverageDayAsync(ct);
        if (day <= 0)
        {
            // A new shop has no usual day yet.
            return;
        }

        var since = clock.GetUtcNow() - Window;
        foreach (var source in figures)
        {
            foreach (var given in (await source.GetGivenAwayAsync(since, ct)).Where(g => g.Amount > day || (g.Count >= Several && g.Amount > day * Much)))
            {
                // Once a day is enough. It is written down apart from the message, so at worst a message is missing when the server stops here.
                if (!await notes.MayTryAsync($"unusual:{given.Name}", given.Actor.Id.ToString(), most: 1, Window, ct))
                {
                    continue;
                }

                var name = (await names.LoadAsync([given.Actor], ct))[given.Actor].Name;
                await messages.TellOwnerAsync("An account gives away more than usual",
                    $"{name} {given.Name} {given.Count} times in the last 24 hours, {DecimalText.Format(given.Amount)} {currency.Code} together. The shop sells "
                    + $"about {DecimalText.Format(decimal.Round(day))} {currency.Code} on an average day. "
                    + "Maybe somebody else uses this account: look at what it did. The page \"Staff\" leads there, and the page \"Security\" for your own account.", ct);
                await unitOfWork.SaveChangesAsync(ct);
            }
        }
    }
}
