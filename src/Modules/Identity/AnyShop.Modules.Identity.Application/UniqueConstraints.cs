namespace AnyShop.Modules.Identity.Application;

/// <summary>Constraint names that handlers turn into a message for the user.</summary>
public static class UniqueConstraints
{
    public const string Email = "ix_users_email";
    public const string RoleName = "ix_roles_name";
    public const string Credential = "ix_passkeys_credential_id";
    public const string WaitingChange = "ix_pending_changes_waiting_kind";
}
