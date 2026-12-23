using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Domain.Passkeys;
using AnyShop.Modules.Identity.Domain.Users;

namespace AnyShop.Modules.Identity.Application.Abstractions;

/// <summary>The two halves of every passkey exchange: a challenge to the browser, and its answer.</summary>
public interface IPasskeys
{
    Task<PasskeyChallenge> StartAddingAsync(User user);

    /// <param name="credential">What the browser answered.</param>
    Task<Result<PasskeyCredential>> FinishAddingAsync(User user, Guid challengeId, string? credential);

    /// <param name="user">The account that has to answer, or null to let the device choose one.</param>
    Task<PasskeyChallenge> StartProvingAsync(User? user);

    /// <summary>Finds out whose passkey it is, and records that it was used. The caller saves the change.</summary>
    /// <param name="userId">The account that has to answer, or null for signing in.</param>
    Task<Result<Guid>> FinishProvingAsync(Guid? userId, Guid challengeId, string? credential, CancellationToken ct);
}
