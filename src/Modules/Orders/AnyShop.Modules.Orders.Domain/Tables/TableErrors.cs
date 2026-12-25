using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Orders.Domain.Tables;

public static class TableErrors
{
    /// <summary>The same answer for a code that never existed, one that ended, and a closed shop.</summary>
    public static readonly Error NotFound = Error.NotFound("This code does not work any more. Please order at the counter.");

    public static readonly Error CodeNotFound = Error.NotFound("This table has no code any more.");

    public static readonly Error RequestNotFound = Error.NotFound("This order of a table does not exist any more.");

    public static readonly Error Off = Error.Conflict("table_codes_off", "Guests cannot order with their phones in this shop. The owner can turn it on in the shop settings, together with tables that pay at the end.");

    public static readonly Error TooMany = Error.Conflict("table_waits", "Your table waits for an answer already. Please wait a moment, or ask at the counter.");

    public static Error SoldOut(string product) => Error.Conflict("sold_out", $"\"{product}\" is sold out. Take it off and send the rest.");

    public static readonly Error OffMenu = Error.Conflict("off_menu", "Something of this is not on the menu any more. Load the page again and choose once more.");

    public static readonly Error PriceChanged = Error.Conflict("total_changed", "A price has changed in the meantime. Look at the new total and send it again.");

    public static Error Answered(string table) => Error.Conflict("already_answered", $"Somebody else has answered \"{table}\" already.");

    public static Error NotSold(string product) => Error.Conflict("not_sold", $"The shop does not sell \"{product}\" any more. Refuse the order and tell the guests.");
}
