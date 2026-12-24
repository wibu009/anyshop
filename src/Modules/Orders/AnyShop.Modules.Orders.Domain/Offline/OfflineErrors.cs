using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Orders.Domain.Offline;

public static class OfflineErrors
{
    public static readonly Error TillNotFound = Error.NotFound("This till does not exist.");
    public static readonly Error TillWaiting = Error.Conflict("till_waiting", "The owner has not allowed this till yet.");
    public static readonly Error TillBlocked = Error.Conflict("till_blocked", "This till is blocked. Set it up again as a new one.");
    public static readonly Error SaleNotFound = Error.NotFound("This offline sale does not exist.");
    public static readonly Error Reviewed = Error.Conflict("already_reviewed", "Nobody has to decide about this sale any more. Load the page again.");
    public static readonly Error InTheBooks = Error.Conflict("sale_recorded", "This sale is in the books already. Take the goods back on the page of the order instead.");
    public static readonly Error NotLookedAt = Error.Conflict("offline_sale_open",
        "Something about this offline sale does not fit. Somebody who may review offline sales has to look at it, or take the goods back.");

    public static readonly Error ReasonNeeded = Error.InvalidField("note", "Write why this sale did not happen.");
}
