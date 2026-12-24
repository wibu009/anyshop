using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Accounting.Domain;

public static class BookErrors
{
    public static readonly Error WholeShop = Error.Forbidden("The books are about the whole shop. Only somebody who works at all locations can see them.");
    public static readonly Error NoPack = Error.InvalidField("pack", "Choose a set of books.");
    public static readonly Error ExpenseNotFound = Error.NotFound("This expense does not exist.");
    public static readonly Error Reversed = Error.Conflict("already_reversed", "Somebody reversed this expense already.");
    public static readonly Error IsReversal = Error.Conflict("is_reversal", "This entry reverses another one. Write the expense down again instead.");
    public static readonly Error MoveNotFound = Error.NotFound("This entry does not exist.");
    public static readonly Error MoveReversed = Error.Conflict("already_reversed", "Somebody reversed this entry already.");
    public static readonly Error MoveIsReversal = Error.Conflict("is_reversal", "This entry reverses another one. Write it down again instead.");
    public static readonly Error NoDrawer = Error.InvalidField("cashShiftId", "Choose an open cash register.");
    public static readonly Error PeriodNotFound = Error.NotFound("This period does not exist.");
    public static readonly Error NotOver = Error.InvalidField("to", "This period is not over yet.");

    public static readonly Error TooLong = Error.Invalid("too_many_rows", "These are more rows than a spreadsheet can have. Choose a shorter time.");

    public static Error Closed(ClosedPeriod period) => Error.Conflict("period_closed", $"The books from {period.From:yyyy-MM-dd} to {period.To:yyyy-MM-dd} are closed. Open them again, or choose another day.");
}
