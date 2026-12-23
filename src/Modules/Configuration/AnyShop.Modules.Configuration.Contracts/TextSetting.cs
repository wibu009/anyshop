namespace AnyShop.Modules.Configuration.Contracts;

public sealed record TextSetting(string Key, string Group, string Name, string Description, string Default, int MaxLength)
    : Setting<string>(Key, Group, Name, Description, Default)
{
    public override string Requirement => $"text of at most {MaxLength} characters";

    protected override bool IsAllowed(string value) => value.Length <= MaxLength;
}
