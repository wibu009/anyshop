using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Orders.Domain.Customers;

public static class CustomerErrors
{
    public static readonly Error NotFound = Error.NotFound("This customer does not exist.");
    public static readonly Error Unknown = Error.InvalidField("customerId", "This customer does not exist any more. Choose another one.");
    public static readonly Error PhoneTaken = Error.InvalidField("phone", "Another customer has this phone number already. Search for it.");
    public static readonly Error CreditNotAllowed = Error.Forbidden("Your role may not let customers pay later.");
    public static readonly Error StillOwes = Error.Conflict("customer_owes", "This customer still owes the shop money, so it needs the details.");
    public static readonly Error OtherLocations = Error.Forbidden("This customer also bought at locations where you do not work. Somebody who works everywhere has to do this.");
    public static readonly Error PayFirst = Error.Conflict("order_unpaid", "The customer has not paid for all of these goods yet. Take them back first, and sell the other ones then.");

    public static readonly Error PeopleOnly = Error.Forbidden("Only a person can do this, not an AI.");
    public static readonly Error PointsNeedCustomer = Error.InvalidField("points", "Choose whose points they are.");
    public static readonly Error PointsOff = Error.Conflict("points_off", "Nobody can pay with points in this shop. The owner decides in the shop settings what a point is worth.");

    public static readonly Error GroupTaken = Error.InvalidField("name", "Another group has this name already.");

    public static readonly Error GroupNotFound = Error.InvalidField("groupId", "This group does not exist any more. Choose another one.");

    public static Error TooManyGroups(int most) => Error.Conflict("too_many_groups", $"There can be at most {most} groups.");

    public static Error TooFewPoints(long left) => Error.Conflict("too_few_points", $"This customer has only {left} points.");

    public static Error OverLimit(decimal left) => Error.Conflict("credit_limit", left > 0
        ? $"This customer may only owe {DecimalText.Format(left)} more."
        : "This customer may not owe more. Take the whole amount now.");

    public static Error TooMuch(decimal due) => Error.InvalidField("amount", $"This customer only owes {DecimalText.Format(due)}.");
}
