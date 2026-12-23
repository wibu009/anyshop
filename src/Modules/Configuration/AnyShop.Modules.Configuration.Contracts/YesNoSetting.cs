namespace AnyShop.Modules.Configuration.Contracts;

public sealed record YesNoSetting(string Key, string Group, string Name, string Description, bool Default)
    : Setting<bool>(Key, Group, Name, Description, Default)
{
    public override string Requirement => "true or false";

    protected override bool IsAllowed(bool value) => true;
}
