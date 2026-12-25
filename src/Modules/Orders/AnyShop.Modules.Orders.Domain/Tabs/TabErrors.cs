using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Orders.Domain.Tabs;

public static class TabErrors
{
    public static readonly Error NotFound = Error.NotFound("This tab does not exist.");

    public static readonly Error Off = Error.Conflict("tabs_off", "This shop does not use tabs. The owner can turn them on in the shop settings.");

    public static Error NameTaken(string name) =>
        Error.Conflict("tab_name_taken", $"\"{name}\" has an open tab already.");

    public static Error Closed(string name) =>
        Error.Conflict("tab_closed", $"\"{name}\" is paid already. Open a new tab.");

    public static Error Changed(string name) =>
        Error.Conflict("tab_changed", $"Somebody else changed the tab of \"{name}\" in the meantime. Look at it again.");

    public static Error TooLong(int most) =>
        Error.Conflict("tab_too_long", $"A tab can have at most {most} lines that nobody has paid. Let the guests pay some of them first.");

    public static Error NeedsSerial(string product) =>
        Error.Conflict("tab_needs_serial", $"\"{product}\" has a serial number, so it cannot wait on a tab. Sell it at once.");
}
