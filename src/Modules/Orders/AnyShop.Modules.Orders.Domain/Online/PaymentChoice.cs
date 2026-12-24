namespace AnyShop.Modules.Orders.Domain.Online;

/// <summary>How the customer wants to pay an online order.</summary>
public enum PaymentChoice
{
    /// <summary>Cash to the carrier, or at the counter when picking it up.</summary>
    OnReceipt,

    /// <summary>In advance. The order expires if the money does not come (rule 5.4).</summary>
    BankTransfer,

    /// <summary>In advance, through a payment gateway.</summary>
    Online,
}
