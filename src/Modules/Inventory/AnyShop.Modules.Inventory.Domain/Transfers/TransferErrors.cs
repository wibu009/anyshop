using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Inventory.Domain.Transfers;

public static class TransferErrors
{
    public static readonly Error NotFound = Error.NotFound("These goods are not on their way.");

    public static readonly Error SamePlace = Error.InvalidField("toId", "Choose another location than the one that sends the goods.");

    public static readonly Error Received = Error.Conflict("transfer_received", "Somebody already received these goods, with other quantities. Load the page again.");

    public static readonly Error LossNeedsPermission = Error.Forbidden("Some of the goods that came back are missing. Somebody who may write off lost goods has to take them back.");

    public static readonly Error WrongQuantity = Error.InvalidField("arrived", "Not more than what was sent can arrive. If there is more, receive all of it, and then count the stock.");
}
