namespace AnyShop.Modules.Orders.Domain.Online;

/// <summary>What the customer agreed to when placing an online order. Later settings do not change it (rule 9.2).</summary>
/// <param name="Deposit">What the customer pays in advance, if it is not everything (rule 5.25).</param>
/// <param name="PayBefore">Only for payment in advance.</param>
/// <param name="ConfirmBefore">Only for payment on receipt, if the shop wants to look at every order in time.</param>
/// <param name="ReturnDays">Counted from the day the customer gets the goods. 0 means they can always come back.</param>
/// <param name="TrackingHash">The hash of the secret in the customer's link (rule 10.1).</param>
/// <param name="ArriveUntil">The day until which the goods should be with the customer, or ready to be picked up.</param>
/// <param name="CarrierId">Whose fee the customer pays, if the shop asked a carrier for it.</param>
public sealed record OnlineTerms(
    DeliveryMethod Delivery, PaymentChoice Payment, decimal DeliveryFee, bool PricesIncludeTax, DateTimeOffset? PayBefore, DateTimeOffset? ConfirmBefore,
    int ReturnDays, string TrackingHash, DateOnly? ArriveFrom = null, DateOnly? ArriveUntil = null, Guid? CarrierId = null,
    OrderSource Source = OrderSource.Web, string? DiscountReason = null, bool TellsCustomer = false, string? SealedToken = null, decimal Deposit = 0);
