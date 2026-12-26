using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Inventory.Domain.Stock;

public static class StockErrors
{
    public static readonly Error PriceNotAllowed = Error.Forbidden(
        "Your role does not allow setting prices. Receive the pieces without a price of their own.");

    /// <param name="expired">Somebody sees these on the shelf and wonders.</param>
    public static Error Insufficient(string product, string sku, decimal onHand, decimal requested, decimal expired = 0) =>
        Error.Conflict("insufficient_stock", expired > 0
            ? $"Not enough stock of \"{product}\" ({sku}): {DecimalText.Format(onHand)} available, {DecimalText.Format(requested)} requested. {DecimalText.Format(expired)} more have expired."
            : $"Not enough stock of \"{product}\" ({sku}): {DecimalText.Format(onHand)} available, "
            + $"{DecimalText.Format(requested)} requested.");

    /// <summary>For customers, who do not know the codes of the shop.</summary>
    public static Error NotEnoughToReserve(string product, decimal available) =>
        Error.Conflict("insufficient_stock", available == 0 ? $"\"{product}\" is sold out." : $"There are only {DecimalText.Format(available)} of \"{product}\" left.");

    public static Error PromisedToOthers(string product) =>
        Error.Conflict("promised_to_others", $"The \"{product}\" that is there belongs to orders that came earlier. This order gets the next ones.");

    public static Error SerialNotInStock(string serial) =>
        Error.Conflict("serial_not_in_stock", $"The piece with serial number {serial} is not in stock at this location.");

    public static Error SerialReserved(string serial) =>
        Error.Conflict("serial_reserved", $"The piece with serial number {serial} belongs to an online order. Take another one, or cancel that order first.");

    public static Error SerialExists(string serial) =>
        Error.Conflict("serial_exists", $"The piece with serial number {serial} is already in stock.");

    public static Error SerialNotSold(string serial) =>
        Error.Conflict("serial_not_sold", $"The piece with serial number {serial} no longer belongs to this order, so it cannot come back on it.");

    public static Error SerialsRequired(string product) =>
        Error.InvalidField("lines", $"\"{product}\" is counted by serial number. Give the serial number of every piece.");

    public static Error HasNone(string product) =>
        Error.InvalidField("lines", $"\"{product}\" is made when somebody orders it, so it has no stock.");

    public static readonly Error BatchExists = Error.Conflict("batch_exists", "There is another batch with this number and date already. Write this one off, and receive it again.");

    public static readonly Error BatchNotFound = Error.NotFound("This batch does not exist.");

    public static Error NotInBatch(string product, decimal requested) =>
        Error.Conflict("insufficient_stock", $"This batch of \"{product}\" does not have {DecimalText.Format(requested)} any more.");

    public static Error BatchesNotUsed(string product) => Error.InvalidField("lines", $"\"{product}\" has no batches.");

    public static Error SerialsNotUsed(string product) => Error.InvalidField("lines", $"\"{product}\" has no serial numbers.");

    public static Error Archived(string product) =>
        Error.Conflict("variant_archived", $"\"{product}\" is archived, so it cannot be received. Bring it back first.");
}
