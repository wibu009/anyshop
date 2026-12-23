namespace AnyShop.Modules.Configuration.Contracts;

public sealed record ChoiceSetting(
    string Key, string Group, string Name, string Description, string Default, IReadOnlyList<string> Choices)
    : Setting<string>(Key, Group, Name, Description, Default)
{
    public override string Requirement => $"one of: {string.Join(", ", Choices)}";

    protected override bool IsAllowed(string value) => Choices.Contains(value);
}
