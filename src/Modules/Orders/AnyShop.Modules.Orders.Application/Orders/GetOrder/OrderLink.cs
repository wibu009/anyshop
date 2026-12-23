namespace AnyShop.Modules.Orders.Application.Orders.GetOrder;

/// <summary>Another order that belongs to the same exchange.</summary>
public sealed record OrderLink(Guid Id, string Number);
