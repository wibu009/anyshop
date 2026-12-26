using AnyShop.Modules.Orders.Domain.Pricing;

namespace AnyShop.Modules.Orders.Application.Online;

/// <summary>What only the staff can do when they write down an order.</summary>
internal sealed record StaffSale(Discount? Discount, string? PhoneKey = null);
