using System.Text.Json.Nodes;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Application.Abstractions;
using AnyShop.Modules.Identity.Domain.Passkeys;
using AnyShop.Modules.Identity.Domain.Users;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;

namespace AnyShop.Modules.Identity.Infrastructure.Passkeys;

/// <summary>Uses the WebAuthn implementation of ASP.NET Core.</summary>
internal sealed partial class WebAuthnPasskeys(
    IPasskeyHandler<User> handler, ChallengeStore challenges, IPasskeyRepository passkeys, IHttpContextAccessor accessor, TimeProvider clock,
    ILogger<WebAuthnPasskeys> logger) : IPasskeys
{
    /// <summary>Far more than any device sends.</summary>
    private const int MaxLength = 20_000;

    private HttpContext Context => accessor.HttpContext ?? throw new InvalidOperationException("A passkey needs a request.");

    public async Task<PasskeyChallenge> StartAddingAsync(User user)
    {
        var options = await handler.MakeCreationOptionsAsync(
            new PasskeyUserEntity { Id = user.Id.ToString(), Name = user.Email, DisplayName = user.Name }, Context);
        return await ChallengeAsync(ChallengePurpose.AddPasskey, user.Id, options.AttestationState, options.CreationOptionsJson);
    }

    public async Task<Result<PasskeyCredential>> FinishAddingAsync(User user, Guid challengeId, string? credential)
    {
        if (credential is not { Length: > 0 and <= MaxLength }
            || await challenges.TakeAsync(challengeId, ChallengePurpose.AddPasskey, user.Id) is not { } challenge)
        {
            return PasskeyErrors.Refused;
        }

        var result = await handler.PerformAttestationAsync(
            new PasskeyAttestationContext { HttpContext = Context, CredentialJson = credential, AttestationState = challenge.Text });
        if (!result.Succeeded || result.UserEntity.Id != user.Id.ToString())
        {
            LogRefused(result.Failure?.Message);
            return PasskeyErrors.Refused;
        }

        return ToCredential(result.Passkey);
    }

    public async Task<PasskeyChallenge> StartProvingAsync(User? user)
    {
        var options = await handler.MakeRequestOptionsAsync(user, Context);
        return await ChallengeAsync(ChallengePurpose.Prove, user?.Id, options.AssertionState, options.RequestOptionsJson);
    }

    public async Task<Result<Guid>> FinishProvingAsync(Guid? userId, Guid challengeId, string? credential, CancellationToken ct)
    {
        if (credential is not { Length: > 0 and <= MaxLength }
            || await challenges.TakeAsync(challengeId, ChallengePurpose.Prove, userId) is not { } challenge)
        {
            return PasskeyErrors.Refused;
        }

        var result = await handler.PerformAssertionAsync(
            new PasskeyAssertionContext { HttpContext = Context, CredentialJson = credential, AssertionState = challenge.Text });
        if (!result.Succeeded || (userId is not null && result.User.Id != userId))
        {
            LogRefused(result.Failure?.Message);
            return PasskeyErrors.Refused;
        }

        var passkey = (await passkeys.FindByCredentialAsync(result.Passkey.CredentialId, ct))!;
        passkey.Use(ToCredential(result.Passkey), clock.GetUtcNow());
        return result.User.Id;
    }

    private async Task<PasskeyChallenge> ChallengeAsync(ChallengePurpose purpose, Guid? userId, string? state, string options) =>
        new(await challenges.AddAsync(purpose, userId, state), JsonNode.Parse(options)!);

    private static PasskeyCredential ToCredential(UserPasskeyInfo p) =>
        new(p.CredentialId, p.PublicKey, p.CreatedAt, p.SignCount, p.Transports ?? [], p.IsUserVerified, p.IsBackupEligible, p.IsBackedUp,
            p.AttestationObject, p.ClientDataJson);

    [LoggerMessage(LogLevel.Information, "A passkey was refused: {Reason}")]
    private partial void LogRefused(string? reason);
}
