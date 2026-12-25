namespace AnyShop.Modules.Orders.Domain.Orders;

/// <summary>What a customer chose for a line, such as a topping, with its name and price at that time (rules 2.14 and 5.6).</summary>
/// <param name="Id">The keys of the group and of the thing in the configuration, for example <c>topping/pearls</c>.</param>
public sealed record LineExtra(string Id, string Group, string Name, decimal Price);
