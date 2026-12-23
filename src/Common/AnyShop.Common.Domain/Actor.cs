namespace AnyShop.Common.Domain;

/// <summary>Who did something, and for whom if they acted for another person (rule 10.6).</summary>
public sealed record Actor(ActorType Type, Guid Id, Guid? OnBehalfOfId);
