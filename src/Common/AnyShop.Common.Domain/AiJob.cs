namespace AnyShop.Common.Domain;

/// <summary>The work that an AI worker can have. Every worker has exactly one.</summary>
public enum AiJob
{
    /// <summary>Suggest which goods to order again.</summary>
    Reorder,

    /// <summary>Change the look of the web shop in a draft, as a person asked.</summary>
    Design,
}
