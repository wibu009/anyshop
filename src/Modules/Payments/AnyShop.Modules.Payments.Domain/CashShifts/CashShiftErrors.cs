using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Payments.Domain.CashShifts;

public static class CashShiftErrors
{
    public static readonly Error NotFound = Error.NotFound("This cash shift does not exist.");

    public static readonly Error Closed = Error.Conflict("shift_closed", "This cash shift is already closed, so it cannot change any more.");

    public static readonly Error NoneOpen = Error.Conflict(
        "no_open_shift", "No cash shift is open at this location. Open one before taking or paying out cash.");

    public static readonly Error SeveralOpen = Error.InvalidField("cashShiftId", "Several cash shifts are open at this location. Choose one.");

    public static Error RegisterInUse(string register) => Error.Conflict(
        "register_in_use", $"The cash register \"{register}\" already has an open shift. Close it first, or use another name.");

    public static Error NotEnoughCash(decimal expected) => Error.Conflict("not_enough_cash",
        $"The drawer should hold only {DecimalText.Format(expected)}. Add cash to the shift first.");
}
