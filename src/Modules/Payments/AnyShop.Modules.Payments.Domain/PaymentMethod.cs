namespace AnyShop.Modules.Payments.Domain;

public enum PaymentMethod
{
    Cash,

    /// <summary>Goods from another order paid for this one. No money moved.</summary>
    Exchange,

    /// <summary>A person saw the money on the bank account of the shop (rule 6.3).</summary>
    BankTransfer,

    /// <summary>The customer paid the carrier, who owes it to the shop until it pays out (rule 6.8).</summary>
    CashOnDelivery,

    /// <summary>A payment gateway confirmed it (rule 6.2).</summary>
    Gateway,

    /// <summary>A gift card paid. The money came in when the card was sold (rule 6.10).</summary>
    GiftCard,
}
