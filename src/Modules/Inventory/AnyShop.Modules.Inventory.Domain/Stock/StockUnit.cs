using AnyShop.Common.Domain;

namespace AnyShop.Modules.Inventory.Domain.Stock;

/// <summary>One piece with a serial number. The variant must be locked before it changes.</summary>
public sealed class StockUnit
{
    private StockUnit()
    {
    }

    public Guid Id { get; private set; }
    public Guid VariantId { get; private set; }
    public string Serial { get; private set; } = null!;

    /// <summary>Where the piece is, or was before it left.</summary>
    public Guid LocationId { get; private set; }
    public UnitStatus Status { get; private set; }

    /// <summary>What this piece cost (rule 4.2).</summary>
    public decimal UnitCost { get; private set; }

    /// <summary>Only if this piece has its own price, such as a used phone (rule 2.3).</summary>
    public decimal? Price { get; private set; }
    public string? Note { get; private set; }
    public Guid GoodsReceiptId { get; private set; }

    /// <summary>The order that holds it, or the last one that sold it. Only this order can bring it back (rule 7.5).</summary>
    public Guid? OrderId { get; private set; }

    public static StockUnit Receive(Guid variantId, string serial, Guid locationId, decimal unitCost, decimal? price, Guid receiptId) =>
        new()
        {
            Id = Guid.CreateVersion7(), VariantId = variantId, Serial = serial, LocationId = locationId, Status = UnitStatus.InStock,
            UnitCost = unitCost, Price = price, GoodsReceiptId = receiptId,
        };

    public bool IsInStockAt(Guid locationId) => Status == UnitStatus.InStock && LocationId == locationId;

    /// <summary>In the building, also if an order holds it.</summary>
    public bool IsOnHandAt(Guid locationId) => Status is UnitStatus.InStock or UnitStatus.Reserved && LocationId == locationId;

    public bool TryReserve(Guid locationId, Guid orderId)
    {
        if (!IsInStockAt(locationId))
        {
            return false;
        }

        (Status, OrderId) = (UnitStatus.Reserved, orderId);
        return true;
    }

    /// <summary>Does nothing if the piece got lost while the order held it.</summary>
    public void Release(Guid orderId)
    {
        if (Status == UnitStatus.Reserved && OrderId == orderId)
        {
            (Status, OrderId) = (UnitStatus.InStock, null);
        }
    }

    /// <summary>The shop gets a piece again that it had before, such as a phone it bought back or had repaired.</summary>
    public bool TryReceiveAgain(Guid locationId, decimal unitCost, decimal? price, Guid receiptId)
    {
        if (Status is UnitStatus.InStock or UnitStatus.Reserved)
        {
            return false;
        }

        (Status, LocationId, UnitCost, Price, GoodsReceiptId, OrderId) = (UnitStatus.InStock, locationId, unitCost, price, receiptId, null);
        return true;
    }

    /// <summary>It goes to another location. An order that holds it keeps it where it is.</summary>
    public bool TryMove(Guid fromId, Guid toId)
    {
        if (!IsInStockAt(fromId))
        {
            return false;
        }

        LocationId = toId;
        return true;
    }

    /// <param name="orderId">Only if it is sold.</param>
    public bool TryLeave(Guid locationId, UnitStatus reason, Guid? orderId)
    {
        // A piece that an order holds can break or get lost, but nobody else can buy it.
        if (reason == UnitStatus.Sold ? !IsInStockAt(locationId) : !IsOnHandAt(locationId))
        {
            return false;
        }

        (Status, OrderId) = (reason, orderId);
        return true;
    }

    /// <summary>It was sold without a connection, so it is gone even if an online order holds it (rule 8.2).</summary>
    /// <returns>False if it was not here any more, for example because it was sold twice (rule 8.3).</returns>
    public bool TryLeaveInAnyCase(Guid locationId, Guid orderId)
    {
        if (!IsOnHandAt(locationId))
        {
            return false;
        }

        (Status, OrderId) = (UnitStatus.Sold, orderId);
        return true;
    }

    /// <summary>The customer brings it back. It must still belong to this order, so one piece never comes back twice.</summary>
    public bool TryTakeBack(Guid orderId, Guid locationId, UnitStatus becomes)
    {
        if (Status != UnitStatus.Sold || OrderId != orderId)
        {
            return false;
        }

        (Status, LocationId, OrderId) = (becomes, locationId, null);
        return true;
    }

    /// <summary>A stock count found a lost piece.</summary>
    public bool TryFind(Guid locationId)
    {
        if (Status != UnitStatus.Lost)
        {
            return false;
        }

        (Status, LocationId) = (UnitStatus.InStock, locationId);
        return true;
    }

    public void ChangePrice(decimal? price) => Price = price;

    public void ChangeNote(string? note) => Note = note;
}
