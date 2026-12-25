using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Secrets;
using AnyShop.Modules.Identity.Domain.Authenticators;
using AnyShop.Modules.Identity.Domain.Passkeys;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Identity.Application.Authenticators;

/// <summary>What a typed code says about the person.</summary>
internal enum CodeAnswer
{
    /// <summary>The account has no authenticator app, so there is nothing to ask for.</summary>
    NotSetUp,
    Missing,
    Wrong,
    Right,

    /// <summary>One of the codes for a lost phone. It does not work again.</summary>
    Recovery,

    /// <summary>The server has another Secrets:Key than before. That is not the fault of the person.</summary>
    Unreadable,
}

/// <summary>The only place that compares a code.</summary>
internal sealed class SecondStep(IAuthenticatorRepository authenticators, ISecretBox secrets, IReadDb db, TimeProvider clock)
{
    public static string PurposeOf(Guid userId) => $"authenticator:{userId}";

    public Task<bool> HasPasskeyAsync(Guid userId, CancellationToken ct) => db.Query<Passkey>().AnyAsync(p => p.UserId == userId, ct);

    /// <summary>The account must be locked, so a code counts only once. The caller counts wrong ones and saves.</summary>
    public async Task<CodeAnswer> CheckAsync(Guid userId, string? code, CancellationToken ct)
    {
        if (await authenticators.FindAsync(userId, ct) is not { } authenticator)
        {
            return CodeAnswer.NotSetUp;
        }

        var typed = RecoveryCodes.Normalize(code);
        if (typed.Length == 0)
        {
            return CodeAnswer.Missing;
        }

        if (typed.Length > TimeCodes.Digits)
        {
            return authenticator.UseRecoveryCode(RecoveryCodes.Hash(typed)) ? CodeAnswer.Recovery : CodeAnswer.Wrong;
        }

        if (secrets.Open(PurposeOf(userId), authenticator.SealedKey) is not { } key)
        {
            return CodeAnswer.Unreadable;
        }

        if (TimeCodes.FindStep(Convert.FromBase64String(key), typed, clock.GetUtcNow(), authenticator.LastStep) is not { } step)
        {
            return CodeAnswer.Wrong;
        }

        authenticator.Accept(step);
        return CodeAnswer.Right;
    }
}
