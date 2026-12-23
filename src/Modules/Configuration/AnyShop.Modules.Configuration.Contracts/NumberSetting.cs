namespace AnyShop.Modules.Configuration.Contracts;

/// <summary>A whole number.</summary>
public sealed record NumberSetting(string Key, string Group, string Name, string Description, decimal Default, decimal Min, decimal Max)
    : Setting<decimal>(Key, Group, Name, Description, Default)
{
    public override string Requirement => $"a whole number from {Min} to {Max}";

    protected override bool IsAllowed(decimal value) => value >= Min && value <= Max && decimal.IsInteger(value);
}
