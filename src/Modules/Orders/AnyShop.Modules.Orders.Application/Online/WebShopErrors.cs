using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Orders.Application.Online;

internal static class WebShopErrors
{
    public static readonly Error Closed = Error.NotFound("This web shop is closed at the moment.");

    public static readonly Error NoLocation = Error.Conflict("no_location", "No location sends orders yet. Choose one on the page \"Web shop\".");

    public static readonly Error TooManyOpen = Error.Conflict(
        "too_many_open_orders", "This phone number already has several open orders. Wait until they are done, or call the shop.");

    public static readonly Error DeliveryNotOffered = Error.InvalidField("delivery", "The shop does not offer this at the moment. Choose again.");

    public static readonly Error NoPlace = Error.InvalidField("contact.ward", "Choose the province and the ward, so the carrier finds it.");

    public static readonly Error TooManyPlaces = Error.Conflict("too_many_places", "You asked for the delivery fee of very many addresses. Try again in ten minutes.");

    public static readonly Error QuoteOver = Error.Conflict("quote_over", "The delivery fee was calculated some time ago, so it was asked again. Look at the total, and order again.");

    public static readonly Error PaymentNotOffered = Error.InvalidField("payment", "The shop does not offer this at the moment. Choose again.");

    public static readonly Error NeedsDeposit = Error.InvalidField("payment", "Some of the goods are not there yet, so the shop needs a deposit. Choose a way to pay in advance.");

    public static readonly Error GoodsNotThere = Error.Conflict("goods_not_there", "Some of the goods are not there any more, and come later. Look at the days, and order again if that is fine.");

    public static readonly Error DepositChanged = Error.Conflict("deposit_changed", "The deposit has changed. Look at it, and order again.");

    public static readonly Error TooManyGuesses = Error.Conflict("too_many_guesses",
        "Somebody looked for orders of this phone number too often. Use the link from the end of your order, or try again in an hour.");

    public static readonly Error TrackingNotFound = Error.NotFound("We found no order. Check the link, or the number and the phone number.");

    public static readonly Error CannotCancel = Error.Conflict(
        "cannot_cancel", "This order can no longer be cancelled here. Please contact the shop.");

    public static readonly Error NothingToPay = Error.Conflict("nothing_to_pay", "There is nothing to pay for this order.");

    public static readonly Error PaymentIsChecked = Error.Conflict("payment_is_checked",
        "We are still checking your last payment. Please wait a few minutes before you try again.");

    public static readonly Error PayingTimeOver = Error.Conflict("paying_time_over", "The time to pay for this order is over. Please order again.");

    public static Error NotForSale(string product) => Error.Conflict("not_for_sale", $"\"{product}\" is not for sale any more. Remove it from the cart.");

    public static Error TooManyPieces(string product, decimal most) =>
        Error.Conflict("too_many_pieces", $"You can order at most {DecimalText.Format(most)} of \"{product}\" at once.");
}
