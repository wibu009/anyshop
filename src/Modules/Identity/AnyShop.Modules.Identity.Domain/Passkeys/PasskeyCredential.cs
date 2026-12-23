namespace AnyShop.Modules.Identity.Domain.Passkeys;

/// <summary>The technical part of a passkey, as the browser and the device agreed on it. Contains no secret.</summary>
public sealed record PasskeyCredential(
    byte[] CredentialId, byte[] PublicKey, DateTimeOffset CreatedAt, uint SignCount, IReadOnlyList<string> Transports, bool IsUserVerified,
    bool IsBackupEligible, bool IsBackedUp, byte[] AttestationObject, byte[] ClientDataJson);
