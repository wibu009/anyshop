using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Application.Abstractions;
using AnyShop.Modules.Identity.Application.Accounts;
using AnyShop.Modules.Identity.Application.Users;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Identity.Application.Security;
using AnyShop.Modules.Identity.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Identity.Application.Staff.CreateStaff;

internal sealed class CreateStaffCommandHandler(
    IUserRepository users, StaffInput input, IPasswordHasher passwords, SecurityMessages messages, IAuditLog audit, IUnitOfWork unitOfWork)
    : ICommandHandler<CreateStaffCommand, StaffResponse>
{
    public async Task<Result<StaffResponse>> HandleAsync(CreateStaffCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        Password.Check(checks, command.Password, "password", command.Email, command.Name);
        if (checks.Error is { } error)
        {
            return error;
        }

        if (AiAgentAccounts.IsReserved(User.NormalizeEmail(command.Email)))
        {
            return UserErrors.EmailReserved;
        }

        var work = await input.ReadAsync(command.RoleId, command.AllLocations, command.LocationIds, ct);
        if (!work.IsSuccess)
        {
            return work.Error;
        }

        var created = User.CreateStaff(command.Email, command.Name, passwords.Hash(command.Password!), work.Value);
        if (!created.IsSuccess)
        {
            return created.Error;
        }

        var response = StaffResponse.From(created.Value, hasPasskey: false, hasAuthenticator: false);
        users.Add(created.Value);
        audit.Record(AccountEvents.For(created.Value, "created", $"Created the account {response.Email}") with { After = response });
        await messages.TellOwnerAsync("A new account", $"The account {response.Email} was created in your shop. If you did not do this, close it "
            + "on the page \"Staff\", and sign out everywhere else on the page \"My account\".", ct);
        try
        {
            await unitOfWork.SaveChangesAsync(ct);
        }
        catch (UniqueConstraintException e) when (e.Constraint == UniqueConstraints.Email)
        {
            return UserErrors.EmailTaken;
        }

        return response;
    }
}
