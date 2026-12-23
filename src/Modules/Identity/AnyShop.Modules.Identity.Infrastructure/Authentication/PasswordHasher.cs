using AnyShop.Modules.Identity.Application.Abstractions;
using Microsoft.AspNetCore.Identity;

namespace AnyShop.Modules.Identity.Infrastructure.Authentication;

internal sealed class PasswordHasher : IPasswordHasher
{
    private static readonly PasswordHasher<object> Hasher = new();
    private static readonly object NoUser = new();
    private static readonly string UnusedHash = Hasher.HashPassword(NoUser, Guid.NewGuid().ToString());

    public string Hash(string password) => Hasher.HashPassword(NoUser, password);

    public bool Verify(string? hash, string password) =>
        Hasher.VerifyHashedPassword(NoUser, hash ?? UnusedHash, password) != PasswordVerificationResult.Failed
        && hash is not null;
}
