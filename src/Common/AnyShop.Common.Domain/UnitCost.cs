namespace AnyShop.Common.Domain;

/// <summary>A unit cost can be an average, so it is finer than an amount of money (rule 4.2).</summary>
public static class UnitCost
{
    public const int Decimals = 6;

    public static decimal Round(decimal cost) => Math.Round(cost, Decimals, MidpointRounding.AwayFromZero);
}
