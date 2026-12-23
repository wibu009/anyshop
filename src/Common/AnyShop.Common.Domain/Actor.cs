namespace AnyShop.Common.Domain;

/// <summary>Who did something, and for whom if they acted for another person (rule 10.6).</summary>
public sealed record Actor(ActorType Type, Guid Id, Guid? OnBehalfOfId)
{
    /// <summary>The application itself, for example at startup.</summary>
    public static readonly Actor System = new(ActorType.System, Guid.Empty, OnBehalfOfId: null);

    /// <summary>A guest of the web shop. The order has the contact details.</summary>
    public static readonly Actor Customer = new(ActorType.Human, new Guid("00000000-0000-0000-0000-0000000000c1"), OnBehalfOfId: null);

    /// <summary>Only a person may make decisions such as publishing the configuration.</summary>
    public bool IsHuman => Type == ActorType.Human;
}
