using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Identity.Domain.Passkeys;

namespace AnyShop.Modules.Identity.Application.Security;

/// <summary>What a pending change needs to remember, one record for each kind of change.</summary>
internal sealed record NewPassword(Guid UserId, string PasswordHash);

internal sealed record NewPasskey(Guid UserId, string Name, PasskeyCredential Credential);

internal sealed record RemovedPasskey(Guid UserId, Guid PasskeyId);

/// <param name="SealedKey">Encrypted, like in the account later.</param>
internal sealed record NewAuthenticator(Guid UserId, string SealedKey, long LastStep, IReadOnlyList<string> RecoveryCodeHashes);

internal sealed record RemovedAuthenticator(Guid UserId);

internal sealed record NewDailyRefundLimit(decimal? Limit);

internal sealed record NewNotificationEmail(string Email);

internal sealed record NewPayoutAccount(PayoutAccount? Account);
