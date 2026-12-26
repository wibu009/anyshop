using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Orders.Domain.Repairs;

public static class RepairErrors
{
    public static readonly Error Off = Error.Conflict("repairs_off", "This shop does not take repairs. Turn them on in the shop settings.");

    public static readonly Error NotFound = Error.NotFound("This repair does not exist.");

    public static readonly Error Closed = Error.Conflict("repair_closed", "The customer has it back already.");

    public static readonly Error StillOpen = Error.Conflict("repair_open", "The shop still has something of this customer. Give it back first.");

    public static readonly Error NotReady = Error.Conflict("repair_not_ready", "This repair is not finished yet. Say that it is ready, or give it back without a repair.");

    public static readonly Error NotAStep = Error.InvalidField("status", "Choose what happens now.");

    public static readonly Error NothingToAnswer = Error.Conflict("nothing_to_answer", "The shop does not wait for an answer any more.");

    public static readonly Error PriceChanged = Error.Conflict("estimate_changed", "The shop has changed the price in the meantime. Look at it, and answer again.");

    public static readonly Error NotCovered = Error.InvalidField("isCovered", "This repair is not under warranty.");

    public static readonly Error WhyNotCovered = Error.InvalidField("note", "Tell the customer why the warranty does not cover it.");

    public static readonly Error InRepair = Error.Conflict("in_repair", "The shop has this for a repair. Give it back first, and take it back then.");

    public static readonly Error HasAnotherOwner = Error.Conflict("another_owner", "The shop bought this piece back, so it does not belong to this customer any more.");

    public static readonly Error SaleNotFound = Error.NotFound("Nobody bought this here.");

    public static readonly Error CameBack = Error.Conflict("came_back", "This came back to the shop already, so it does not belong to the customer any more.");

    public static readonly Error OtherLocation = Error.Conflict("repair_elsewhere", "This repair belongs to another location.");

    public static readonly Error WhyFree = Error.InvalidField("reason", "It is not under warranty. Take the money with a sale, or say why it costs nothing.");

    public static Error IsHere(string number) => Error.Conflict("repair_exists", $"The shop has it already, with the number {number}.");

    public static Error WarrantyOver(DateOnly? day) => Error.Conflict("warranty_over",
        day is { } last ? $"The warranty ended on {last:yyyy-MM-dd}. Take it in as a repair that the customer pays." : "It was sold without a warranty. Take it in as a repair that the customer pays.");
}
