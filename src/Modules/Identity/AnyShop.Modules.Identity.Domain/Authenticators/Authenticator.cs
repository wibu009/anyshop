namespace AnyShop.Modules.Identity.Domain.Authenticators;

/// <summary>
/// An app that shows a new code every 30 seconds, as the second step after the password. An account has at most one.
/// </summary>
public sealed class Authenticator
{
    private Authenticator()
    {
    }

    public Guid UserId { get; private set; }

    /// <summary>What the app and the server both know. Encrypted, because the server has to read it again.</summary>
    public string SealedKey { get; private set; } = null!;

    /// <summary>The 30 seconds of the last code that counted. That code and older ones never count again.</summary>
    public long LastStep { get; private set; }

    /// <summary>Hashes of the codes for a lost phone. Each works once and then leaves this list.</summary>
    public IReadOnlyList<string> RecoveryCodeHashes { get; private set; } = [];
    public DateTimeOffset AddedAt { get; private set; }

    public static Authenticator Create(Guid userId, string sealedKey, long lastStep, IReadOnlyList<string> recoveryCodeHashes, DateTimeOffset now) =>
        new() { UserId = userId, SealedKey = sealedKey, LastStep = lastStep, RecoveryCodeHashes = recoveryCodeHashes, AddedAt = now };

    public void Accept(long step) => LastStep = step;

    /// <returns>False if there is no such code, or it was used.</returns>
    public bool UseRecoveryCode(string hash)
    {
        if (!RecoveryCodeHashes.Contains(hash))
        {
            return false;
        }

        RecoveryCodeHashes = [.. RecoveryCodeHashes.Where(h => h != hash)];
        return true;
    }
}
