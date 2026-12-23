namespace AnyShop.Modules.Identity.Domain.Passkeys;

/// <summary>A key on a person's device that proves who they are. The server only has the public half.</summary>
public sealed class Passkey
{
    private Passkey()
    {
    }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }

    /// <summary>Chosen by the person, so they can tell their devices apart.</summary>
    public string Name { get; private set; } = null!;
    public PasskeyCredential Credential { get; private set; } = null!;

    /// <summary>What the lookup at sign-in uses.</summary>
    public byte[] CredentialId { get; private set; } = null!;
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? LastUsedAt { get; private set; }

    public static Passkey Create(Guid userId, string name, PasskeyCredential credential, DateTimeOffset now) =>
        new()
        {
            Id = Guid.CreateVersion7(), UserId = userId, Name = name, Credential = credential, CredentialId = credential.CredentialId,
            CreatedAt = now,
        };

    /// <param name="credential">With the new signature counter, which reveals a copied key.</param>
    public void Use(PasskeyCredential credential, DateTimeOffset now) => (Credential, LastUsedAt) = (credential, now);
}
