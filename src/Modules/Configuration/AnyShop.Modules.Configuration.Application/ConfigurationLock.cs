namespace AnyShop.Modules.Configuration.Application;

internal static class ConfigurationLock
{
    /// <summary>Everything that changes drafts or versions takes turns. It is rare, so one lock keeps it simple.</summary>
    public const string Key = Contracts.IDraftEditor.LockKey;
}
