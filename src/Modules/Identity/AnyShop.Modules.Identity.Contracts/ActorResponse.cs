namespace AnyShop.Modules.Identity.Contracts;

/// <summary>An actor as shown to people.</summary>
public sealed record ActorResponse(string Type, string Name, string? OnBehalfOf);
