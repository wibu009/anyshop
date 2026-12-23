using AnyShop.Modules.Identity.Domain.Passkeys;
using AnyShop.Modules.Identity.Domain.Users;
using Microsoft.AspNetCore.Identity;

namespace AnyShop.Modules.Identity.Infrastructure.Passkeys;

/// <summary>
/// Shows our accounts and passkeys to ASP.NET Core, which does the WebAuthn verification. It only reads; everything
/// else about accounts stays in this module.
/// </summary>
internal sealed class PasskeyStore(IUserRepository users, IPasskeyRepository passkeys) : IUserPasskeyStore<User>
{
    public Task<string> GetUserIdAsync(User user, CancellationToken cancellationToken) => Task.FromResult(user.Id.ToString());

    public Task<string?> GetUserNameAsync(User user, CancellationToken cancellationToken) => Task.FromResult<string?>(user.Email);

    public async Task<User?> FindByIdAsync(string userId, CancellationToken cancellationToken) =>
        Guid.TryParse(userId, out var id) ? await users.FindAsync(id, cancellationToken) : null;

    public async Task<IList<UserPasskeyInfo>> GetPasskeysAsync(User user, CancellationToken cancellationToken) =>
        [.. (await passkeys.GetByUserAsync(user.Id, cancellationToken)).Select(ToInfo)];

    public async Task<User?> FindByPasskeyIdAsync(byte[] credentialId, CancellationToken cancellationToken) =>
        await passkeys.FindByCredentialAsync(credentialId, cancellationToken) is { } passkey
            ? await users.FindAsync(passkey.UserId, cancellationToken)
            : null;

    public async Task<UserPasskeyInfo?> FindPasskeyAsync(User user, byte[] credentialId, CancellationToken cancellationToken) =>
        await passkeys.FindByCredentialAsync(credentialId, cancellationToken) is { } passkey && passkey.UserId == user.Id ? ToInfo(passkey) : null;

    public Task AddOrUpdatePasskeyAsync(User user, UserPasskeyInfo passkey, CancellationToken cancellationToken) => throw ReadOnly();

    public Task RemovePasskeyAsync(User user, byte[] credentialId, CancellationToken cancellationToken) => throw ReadOnly();

    public Task SetUserNameAsync(User user, string? userName, CancellationToken cancellationToken) => throw ReadOnly();

    public Task<string?> GetNormalizedUserNameAsync(User user, CancellationToken cancellationToken) => Task.FromResult<string?>(user.Email);

    public Task SetNormalizedUserNameAsync(User user, string? normalizedName, CancellationToken cancellationToken) => throw ReadOnly();

    public Task<IdentityResult> CreateAsync(User user, CancellationToken cancellationToken) => throw ReadOnly();

    public Task<IdentityResult> UpdateAsync(User user, CancellationToken cancellationToken) => throw ReadOnly();

    public Task<IdentityResult> DeleteAsync(User user, CancellationToken cancellationToken) => throw ReadOnly();

    public Task<User?> FindByNameAsync(string normalizedUserName, CancellationToken cancellationToken) =>
        users.FindByEmailAsync(User.NormalizeEmail(normalizedUserName), cancellationToken);

    public void Dispose()
    {
    }

    private static NotSupportedException ReadOnly() => new("Accounts change only through the commands of this module.");

    private static UserPasskeyInfo ToInfo(Passkey passkey)
    {
        var c = passkey.Credential;
        return new UserPasskeyInfo(c.CredentialId, c.PublicKey, c.CreatedAt, c.SignCount, [.. c.Transports], c.IsUserVerified, c.IsBackupEligible,
            c.IsBackedUp, c.AttestationObject, c.ClientDataJson);
    }
}
