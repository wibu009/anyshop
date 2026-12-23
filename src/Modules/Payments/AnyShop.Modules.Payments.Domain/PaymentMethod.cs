namespace AnyShop.Modules.Payments.Domain;

public enum PaymentMethod
{
    Cash,

    /// <summary>Goods from another order paid for this one. No money moved.</summary>
    Exchange,
}
