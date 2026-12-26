using AnyShop.Common.Application;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Orders.Domain.Pricing;
using AnyShop.Modules.Orders.Domain.Tables;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Tables;

/// <summary>What the guests of a table see after they scan its code (rule 5.24).</summary>
[Public]
public sealed record GetTableMenuQuery(string Code) : IQuery<TableMenuResponse>;

/// <param name="PricesIncludeTax">If not, the bill has more than the menu says.</param>
public sealed record TableMenuResponse(string Table, bool PricesIncludeTax, IReadOnlyList<MenuProductResponse> Products);

/// <param name="Group">The category, or the kind of product if it has none.</param>
public sealed record MenuProductResponse(
    Guid Id, string Name, string Description, string Group, Guid? ImageId, IReadOnlyList<ExtraGroupInfo> Extras, bool TakesNote, IReadOnlyList<MenuVariantResponse> Variants);

public sealed record MenuVariantResponse(Guid Id, string Options, decimal Price, bool IsSoldOut);

internal sealed class GetTableMenuQueryHandler(TableDesk desk, ICatalog catalog, IAvailability availability, ISettings settings) : IQueryHandler<GetTableMenuQuery, TableMenuResponse>
{
    public async Task<Result<TableMenuResponse>> HandleAsync(GetTableMenuQuery query, CancellationToken ct)
    {
        var table = await desk.FindAsync(query.Code, ct);
        if (!table.IsSuccess)
        {
            return table.Error;
        }

        var menu = await catalog.GetMenuAsync(table.Value.LocationId, ct);
        var left = await availability.GetAsync([.. menu.SelectMany(p => p.Variants).Select(v => v.Id)], ct, table.Value.LocationId);
        return new TableMenuResponse(table.Value.Name, await settings.GetAsync(OrderSettings.PricesIncludeTax, ct),
        [
            .. menu.Select(p => new MenuProductResponse(p.Id, p.Name, p.Description, p.Group, p.ImageId, p.Extras, p.TakesNote,
                [.. p.Variants.Select(v => new MenuVariantResponse(v.Id, v.Options, v.Price, left.GetValueOrDefault(v.Id) < 1))])),
        ]);
    }
}

/// <summary>Guests ask for something. Somebody at the counter accepts or refuses it.</summary>
/// <param name="Id">Chosen by the phone, so sending it again asks only once.</param>
/// <param name="ExpectedTotal">What the guests saw, before tax if the shop adds it.</param>
[Public]
public sealed record SendGuestRequestCommand(string Code, Guid Id, decimal? ExpectedTotal, List<GuestRequestLine>? Lines) : ICommand<SaveOutcome>, ITransactionalCommand
{
    // One table after another, so nobody can fill the list of the counter from many phones at once.
    string ITransactionalCommand.LockKey => TableDesk.LockOf(Code);
}

public sealed record GuestRequestLine(Guid VariantId, decimal? Quantity, List<string>? Extras = null, string? Note = null)
{
    internal Extras Choice => new Extras(Extras, Note).Clean();
}

internal sealed class SendGuestRequestCommandHandler(TableDesk desk, ITableRepository tables, ICatalog catalog, IPriceList prices, IAvailability availability, Currency currency, TimeProvider clock)
    : ICommandHandler<SendGuestRequestCommand, SaveOutcome>
{
    private const int MostLines = 30;
    private const int MostOfOne = 20;

    /// <summary>A table of friends who all order with their own phone.</summary>
    private const int MostWaiting = 8;

    public async Task<Result<SaveOutcome>> HandleAsync(SendGuestRequestCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        RequestFingerprint.CheckId(checks, command.Id);
        checks.That(command.ExpectedTotal is not null, "expectedTotal", "The total shown to the customer is required.");
        var lines = checks.Items(command.Lines, "lines");
        checks.That(lines.Count is > 0 and <= MostLines, "lines", $"Choose 1 to {MostLines} things.");
        foreach (var (index, line) in lines.Take(MostLines).Index())
        {
            Quantity.Check(checks, line.Quantity, $"lines.{index}.quantity");
            checks.That(line.Quantity is null or <= MostOfOne, $"lines.{index}.quantity", $"At most {MostOfOne} of one thing. Please ask at the counter for more.");
            line.Choice.Validate(checks, $"lines.{index}");
        }

        if (checks.Error is { } error)
        {
            return error;
        }

        var table = await desk.FindAsync(command.Code, ct);
        if (!table.IsSuccess)
        {
            return table.Error;
        }

        var fingerprint = RequestFingerprint.Of(new { TableId = table.Value.Id, Lines = lines.Select(l => new { l.VariantId, l.Quantity, l.Choice.Key }) });
        if (await tables.LockRequestAsync(command.Id, ct) is { } sent)
        {
            return RequestFingerprint.Compare(sent.Fingerprint, fingerprint);
        }

        if (await tables.CountWaitingAsync(table.Value.Id, ct) >= MostWaiting)
        {
            return TableErrors.TooMany;
        }

        var variants = await catalog.GetVariantsAsync([.. lines.Select(l => l.VariantId).Distinct()], ct);
        if (!variants.IsSuccess || lines.Select(l => variants.Value[l.VariantId]).Any(v => !v.IsOnline || v.IsArchived || v.IsIngredient || v.HasSerials || v.Unit != UnitOfMeasure.Piece))
        {
            // Not even the name of something that guests must not know about.
            return TableErrors.OffMenu;
        }

        var now = await prices.GetAsync([.. lines.Select(l => new PricedQuantity(variants.Value[l.VariantId], 0))], new PricePlace(table.Value.LocationId), ct);
        var left = await availability.GetAsync([.. lines.Select(l => l.VariantId).Distinct()], ct, table.Value.LocationId);
        var items = new List<PricedItem>();
        foreach (var line in lines)
        {
            var variant = variants.Value[line.VariantId];
            if (left.GetValueOrDefault(variant.Id) < lines.Where(l => l.VariantId == variant.Id).Sum(l => l.Quantity))
            {
                return OrderErrors.NotEnough(variant.Label, left.GetValueOrDefault(variant.Id));
            }

            var (item, unclear) = line.Choice.AddTo(
                new PricedItem(variant.Id, variant.ProductName, variant.Options, variant.Sku, null, null, line.Quantity!.Value, now[variant.Id], 0, 0, null), variant);
            if (unclear is not null)
            {
                return unclear;
            }

            items.Add(item);
        }

        if (currency.Round(items.Sum(i => i.UnitPrice * i.Quantity)) != command.ExpectedTotal)
        {
            return TableErrors.PriceChanged;
        }

        tables.Add(GuestRequest.Create(command.Id, table.Value, items.ConvertAll(GuestLine.Of), fingerprint, clock.GetUtcNow()));
        return SaveOutcome.Created;
    }
}

/// <summary>What became of the requests of one phone. Nobody sees what others at the table ordered, because a picture of the code is enough to ask.</summary>
[Public]
public sealed record GetGuestAnswersQuery(string Code, IReadOnlyList<Guid> Ids) : IQuery<IReadOnlyList<GuestAnswerResponse>>;

public sealed record GuestAnswerResponse(Guid Id, string Status, string? Reason);

internal sealed class GetGuestAnswersQueryHandler(TableDesk desk, IReadDb db) : IQueryHandler<GetGuestAnswersQuery, IReadOnlyList<GuestAnswerResponse>>
{
    private const int Most = 50;

    public async Task<Result<IReadOnlyList<GuestAnswerResponse>>> HandleAsync(GetGuestAnswersQuery query, CancellationToken ct)
    {
        var table = await desk.FindAsync(query.Code, ct);
        if (!table.IsSuccess)
        {
            return table.Error;
        }

        var (ids, tableId) = (query.Ids.Take(Most).ToList(), table.Value.Id);
        return Result.From<IReadOnlyList<GuestAnswerResponse>>(await db.Query<GuestRequest>().Where(r => r.TableCodeId == tableId && ids.Contains(r.Id))
            .Select(r => new GuestAnswerResponse(r.Id, r.Status.ToString(), r.Reason)).ToListAsync(ct));
    }
}
