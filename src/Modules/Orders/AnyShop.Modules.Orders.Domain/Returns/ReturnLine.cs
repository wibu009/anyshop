using AnyShop.Modules.Orders.Domain.Orders;

namespace AnyShop.Modules.Orders.Domain.Returns;

public sealed class ReturnLine
{
    private ReturnLine()
    {
    }

    public Guid Id { get; private set; }
    public Guid ReturnId { get; private set; }
    public Guid OrderLineId { get; private set; }
    public decimal Quantity { get; private set; }
    public ReturnCondition Condition { get; private set; }

    internal static ReturnLine WholeLine(OrderLine line) =>
        new() { Id = Guid.CreateVersion7(), OrderLineId = line.Id, Quantity = line.Quantity, Condition = ReturnCondition.Resellable };
}
