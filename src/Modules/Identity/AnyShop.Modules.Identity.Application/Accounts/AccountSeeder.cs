using System.Security.Cryptography;
using AnyShop.Common.Application;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Domain;
using AnyShop.Modules.Identity.Application.Abstractions;
using AnyShop.Modules.Identity.Domain.Passkeys;
using AnyShop.Modules.Identity.Domain.Roles;
using AnyShop.Modules.Identity.Domain.Security;
using AnyShop.Modules.Identity.Domain.Users;
using AnyShop.Modules.Inventory.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AnyShop.Modules.Identity.Application.Accounts;

/// <summary>Creates missing accounts and roles at startup. It never changes an account that exists.</summary>
internal sealed class AccountSeeder(
    IUserRepository users, IRoleRepository roles, IPasskeyRepository passkeys, ISecurityRepository security, IReadDb db, IInventory inventory,
    IPasswordHasher passwords, IUnitOfWork unitOfWork, IdentitySettings settings, Currency currency, TimeProvider clock,
    ILogger<AccountSeeder> logger) : IStartupTask
{
    public async Task RunAsync(CancellationToken ct)
    {
        if (await users.FindOwnerAsync(ct) is null)
        {
            CreateOwner();
        }

        if (!await db.Query<ShopSecurity>().AnyAsync(ct))
        {
            security.Add(ShopSecurity.Default());
        }

        if (!await roles.AnyAsync(ct))
        {
            CreateRoles();
        }

        await unitOfWork.SaveChangesAsync(ct);
        if (settings.AiAgentAccounts)
        {
            await CreateAiAccountsAsync(ct);
            await unitOfWork.SaveChangesAsync(ct);
        }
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

        if (Password.FindProblem(settings.OwnerPassword, email, name: null) is { } problem)
        {
            throw new InvalidOperationException($"Owner:Password cannot be used. {problem}");
        }

        users.Add(User.CreateOwner(email, passwords.Hash(settings.OwnerPassword)));
        logger.LogInformation("Created the owner account from local settings.");
    }

    /// <summary>A useful start. The owner can change or replace all of them.</summary>
    private void CreateRoles()
    {
        Add("Manager", 100, [.. Enum.GetValues<Permission>().Except([Permission.PublishConfiguration])]);
        Add(AiAgentAccounts.StaffRole, 10, [Permission.Sell, Permission.ManageCash, Permission.ViewOrders]);
        Add("Stock keeper", 0, [Permission.ReceiveGoods, Permission.AdjustStock, Permission.ViewLedger, Permission.ManageProducts]);

        void Add(string name, decimal maxDiscountPercent, Permission[] permissions) =>
            roles.Add(Role.Create(name, [.. permissions.Select(p => p.ToString())], maxDiscountPercent, maxRefund: null, needsSecondStep: false, currency).Value);
    }

    private async Task CreateAiAccountsAsync(CancellationToken ct)
    {
        if (await users.FindByEmailAsync(AiAgentAccounts.OwnerEmail, ct) is not { } owner)
        {
            owner = User.CreateSampleAiOwner(AiAgentAccounts.OwnerEmail, passwords.Hash(AiAgentAccounts.OwnerPassword));
            users.Add(owner);
        }

        await AddFixedPasskeyAsync(owner, ct);
        if (await users.FindByEmailAsync(AiAgentAccounts.StaffEmail, ct) is not { } staff)
        {
            var roleId = await db.Query<Role>().Where(r => r.Name == AiAgentAccounts.StaffRole).Select(r => (Guid?)r.Id).FirstOrDefaultAsync(ct);
            var locationId = await inventory.FindLocationAsync(AiAgentAccounts.LocationName, ct);
            if (roleId is null || locationId is null)
            {
                // The owner renamed one of them. An account with other access than intended would be worse than none.
                logger.LogWarning("The AI staff account needs the role {Role} and the location {Location}, so it was not created.",
                    AiAgentAccounts.StaffRole, AiAgentAccounts.LocationName);
                return;
            }

            staff = User.CreateSampleAiStaff(AiAgentAccounts.StaffEmail, passwords.Hash(AiAgentAccounts.StaffPassword), roleId.Value, locationId.Value);
            users.Add(staff);
        }

        await AddFixedPasskeyAsync(staff, ct);
    }

    private async Task AddFixedPasskeyAsync(User account, CancellationToken ct)
    {
        var id = AiAgentAccounts.PasskeyId(account.Email);
        if (await passkeys.FindByCredentialAsync(id, ct) is null)
        {
            var now = clock.GetUtcNow();
            passkeys.Add(Passkey.Create(account.Id, "Fixed development authenticator", new PasskeyCredential(
                id, Convert.FromBase64String(AiAgentAccounts.PasskeyPublicKey), now, SignCount: 0, [], IsUserVerified: true,
                IsBackupEligible: false, IsBackedUp: false, [], []), now));
        }
    }
}
