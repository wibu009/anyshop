namespace AnyShop.Common.Domain;

/// <summary>What a quantity, a price and a cost are about (rule 2.4). Everything but pieces can be divided.</summary>
public enum UnitOfMeasure
{
    Piece,
    Kilogram,
    Meter,
    Liter,
}
