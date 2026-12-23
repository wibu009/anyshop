namespace AnyShop.Modules.Orders.Domain.Orders;

public enum PaymentStatus
{
    Unpaid,
    PartiallyPaid,
    Paid,
    PartiallyRefunded,
    Refunded,
}
