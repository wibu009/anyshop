using System.Globalization;
using AnyShop.Modules.Configuration.Domain.Versions;
using AnyShop.Modules.Identity.Contracts;

namespace AnyShop.Modules.Configuration.Application.Versions;

internal static class VersionAudit
{
    /// <summary>Records only the items that changed.</summary>
    public static AuditEvent For(ConfigurationVersion before, ConfigurationVersion after, string summary)
    {
        var differences = before.Snapshot.DifferencesTo(after.Snapshot);
        return new AuditEvent(
            after.Source == VersionSource.RollBack ? "configuration.rolled-back" : "configuration.published",
            "Configuration", after.Number.ToString(CultureInfo.InvariantCulture), summary)
        {
            Before = differences.Select(d => new { d.Section, d.Key, Value = d.Before }),
            After = differences.Select(d => new { d.Section, d.Key, Value = d.After }),
        };
    }
}
