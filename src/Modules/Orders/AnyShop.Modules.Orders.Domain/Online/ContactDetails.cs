namespace AnyShop.Modules.Orders.Domain.Online;

/// <param name="Address">All of it, also the ward and the province if they are known.</param>
public sealed record ContactDetails(string Name, string Phone, string? Email, string? Address, string? Note, string? Ward = null, string? Province = null);
