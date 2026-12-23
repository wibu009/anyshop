namespace AnyShop.Common.Application.Data;

/// <summary>The database decides about duplicates, so two requests at once cannot both pass.</summary>
public sealed class UniqueConstraintException(string constraint, Exception inner)
    : Exception($"The unique constraint {constraint} was violated.", inner)
{
    public string Constraint { get; } = constraint;
}
