using AnyShop.Common.Application;
using AnyShop.Common.Application.Data;
using AnyShop.Modules.Identity.Application.Abstractions;
using AnyShop.Modules.Identity.Domain.Users;
using Microsoft.Extensions.Logging;

namespace AnyShop.Modules.Identity.Application.Accounts;

/// <summary>Creates missing accounts at startup. It never changes an account that exists.</summary>
internal sealed class AccountSeeder(
    IUserRepository users, IPasswordHasher passwords, IUnitOfWork unitOfWork, IdentitySettings settings,
    ILogger<AccountSeeder> logger) : IStartupTask
{
    private const int MinPasswordLength = 10;

    public async Task RunAsync(CancellationToken ct)
    {
        if (!await users.AnyOwnerAsync(ct))
        {
            CreateOwner();
        }

        if (settings.AiAgentAccounts && await users.FindByEmailAsync(AiAgentAccounts.OwnerEmail, ct) is null)
        {
            users.Add(User.CreateSampleAiAgent(AiAgentAccounts.OwnerEmail, passwords.Hash(AiAgentAccounts.OwnerPassword)));
        }

        await unitOfWork.SaveChangesAsync(ct);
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

        users.Add(User.CreateOwner(email, passwords.Hash(settings.OwnerPassword)));
        logger.LogInformation("Created the owner account from local settings.");
    }
}
