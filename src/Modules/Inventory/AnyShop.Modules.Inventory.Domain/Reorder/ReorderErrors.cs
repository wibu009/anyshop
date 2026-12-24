using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Inventory.Domain.Reorder;

public static class ReorderErrors
{
    public static readonly Error NotFound = Error.NotFound("This suggestion does not exist.");
    public static readonly Error Decided = Error.Conflict("suggestion_decided", "This suggestion is not open any more. Load the page again.");
}
