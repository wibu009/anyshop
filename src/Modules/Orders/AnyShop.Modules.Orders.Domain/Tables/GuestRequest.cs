using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Orders.Domain.Pricing;

namespace AnyShop.Modules.Orders.Domain.Tables;

/// <summary>
/// What guests ask for with their phones (rule 5.24). It becomes a round of the tab when somebody at the counter accepts it.
/// Until then it is nothing: no stock, no money, nothing to make. The shop forgets it after some hours.
/// </summary>
public sealed class GuestRequest
{
    private GuestRequest()
    {
    }

    /// <summary>Chosen by the phone, which finds its answer with it. It is also the ID of the round.</summary>
    public Guid Id { get; private set; }
    public Guid TableCodeId { get; private set; }
    public Guid LocationId { get; private set; }
    public string TableName { get; private set; } = null!;

    /// <summary>With the names and prices that the guests saw.</summary>
    public IReadOnlyList<GuestLine> Lines { get; private set; } = [];
    public string Fingerprint { get; private set; } = null!;
    public GuestRequestStatus Status { get; private set; }

    /// <summary>What the guests read if the shop cannot make it.</summary>
    public string? Reason { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    public static GuestRequest Create(Guid id, TableCode table, IReadOnlyList<GuestLine> lines, string fingerprint, DateTimeOffset now) =>
        new() { Id = id, TableCodeId = table.Id, LocationId = table.LocationId, TableName = table.Name, Lines = lines, Fingerprint = fingerprint, CreatedAt = now };

    /// <returns>False if somebody accepted it before.</returns>
    public Result<bool> Accept() => Answer(GuestRequestStatus.Accepted, reason: null);

    /// <returns>False if somebody refused it before.</returns>
    public Result<bool> Refuse(string reason) => Answer(GuestRequestStatus.Refused, reason);

    private Result<bool> Answer(GuestRequestStatus status, string? reason)
    {
        if (Status == status)
        {
            return false;
        }

        if (Status != GuestRequestStatus.Waiting)
        {
            return TableErrors.Answered(TableName);
        }

        (Status, Reason) = (status, reason);
        return true;
    }
}

public enum GuestRequestStatus
{
    Waiting,
    Accepted,
    Refused,
}

/// <param name="Options">With the names of the extras.</param>
/// <param name="UnitPrice">With the prices of the extras, without tax if the shop adds it.</param>
public sealed record GuestLine(Guid VariantId, string ProductName, string Options, string Sku, IReadOnlyList<LineExtra> Extras, string? Note, decimal UnitPrice, decimal Quantity)
{
    public static GuestLine Of(PricedItem item) => new(item.VariantId, item.ProductName, item.Options, item.Sku, item.Extras, item.Note, item.UnitPrice, item.Quantity);

    /// <summary>For the rules of the shop and the tab, which need no cost.</summary>
    public PricedItem ToItem() => new(VariantId, ProductName, Options, Sku, null, null, Quantity, UnitPrice, 0, 0, null) { Extras = Extras, Note = Note };
}
