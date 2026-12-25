namespace AnyShop.Modules.Identity.Infrastructure.Auditing;

/// <summary>Where a copy of the audit log goes. Only the server decides that, because everything in the shop could be in wrong hands.</summary>
/// <param name="Key">Sent as "Authorization: Bearer". It should allow nothing but adding.</param>
/// <param name="Shop">Sent along, so one storage can serve several shops.</param>
public sealed record AuditCopySettings(Uri? SendTo, string? Key, string Shop)
{
    public static AuditCopySettings Read(string? sendTo, string? key, Uri webUrl)
    {
        if (string.IsNullOrWhiteSpace(sendTo))
        {
            return new AuditCopySettings(null, null, webUrl.Host);
        }

        key = key?.Trim();
        if (key?.Any(c => c is <= ' ' or > '~') == true)
        {
            throw new InvalidOperationException("Audit:Key can only contain letters, digits and signs, and no spaces or line breaks.");
        }

        // The key and the names of people must not travel in the open.
        return Uri.TryCreate(sendTo, UriKind.Absolute, out var address) && (address.Scheme == Uri.UriSchemeHttps || (address.Scheme == Uri.UriSchemeHttp && address.IsLoopback))
            ? new AuditCopySettings(address, key, webUrl.Host)
            : throw new InvalidOperationException("Audit:SendTo has to be a whole address that begins with https://.");
    }
}
