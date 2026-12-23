using AnyShop.Modules.Configuration.Domain.Drafts;

namespace AnyShop.Modules.Configuration.Domain.Versions;

public enum VersionSource
{
    /// <summary>What the shop used before it had versions.</summary>
    Initial,
    Draft,
    RollBack,
}
