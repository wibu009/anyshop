using AnyShop.Shared;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AnyShop.Modules.Identity;

/// <summary>Creates missing accounts at startup. It never changes an account that exists.</summary>
public sealed class AccountSeeder(AnyShopDbContext db, IdentitySettings settings, ILogger<AccountSeeder> logger)
{
    private const int MinPasswordLength = 10;

    public async Task RunAsync(CancellationToken ct)
    {
        if (!await db.Set<User>().AnyAsync(u => !u.IsSample, ct))
        {
            CreateOwner();
        }

        if (settings.AiAgentAccounts && !await db.Set<User>().AnyAsync(u => u.Email == AiAgentAccounts.OwnerEmail, ct))
        {
            Add(AiAgentAccounts.OwnerEmail, AiAgentAccounts.OwnerPassword, ActorType.AiAgent, isSample: true);
        }

        await db.SaveChangesAsync(ct);
    }

    private void CreateOwner()
    {
        var email = User.NormalizeEmail(settings.OwnerEmail);
        if (email.Length == 0 || string.IsNullOrEmpty(settings.OwnerPassword))
        {
            logger.LogWarning(
                "There is no owner account yet. Set Owner:Email and Owner:Password in your local settings and restart. See README.md.");
            return;
        }

        if (AiAgentAccounts.IsReserved(email))
        {
            throw new InvalidOperationException("Owner:Email uses an address that is reserved for AI agents.");
        }

        if (settings.OwnerPassword.Length < MinPasswordLength)
        {
            throw new InvalidOperationException($"Owner:Password needs at least {MinPasswordLength} characters.");
        }

        Add(email, settings.OwnerPassword, ActorType.Human, isSample: false);
        logger.LogInformation("Created the owner account from local settings.");
    }

    private void Add(string email, string password, ActorType type, bool isSample) =>
        db.Add(new User
        {
            Id = Guid.CreateVersion7(), Email = email, Type = type, IsSample = isSample,
            PasswordHash = Passwords.Hash(password),
        });
}

internal static class Passwords
{
    private static readonly PasswordHasher<object> Hasher = new();
    private static readonly object NoUser = new();

    // Checked when the account does not exist, so the response time does not reveal which emails do.
    private static readonly string UnusedHash = Hash(Guid.NewGuid().ToString());

    public static string Hash(string password) => Hasher.HashPassword(NoUser, password);

    public static bool Verify(string? hash, string password) =>
        Hasher.VerifyHashedPassword(NoUser, hash ?? UnusedHash, password) != PasswordVerificationResult.Failed
        && hash is not null;
}
