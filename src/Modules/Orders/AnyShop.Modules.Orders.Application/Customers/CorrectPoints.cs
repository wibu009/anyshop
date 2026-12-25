using AnyShop.Common.Application;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Orders.Domain.Customers;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Customers;

/// <summary>Gives a customer points or takes some away, for example after a mistake. Points are worth money, so the audit log keeps it.</summary>
/// <param name="Id">Chosen by the client, so sending it again changes nothing.</param>
/// <param name="Points">Negative to take some away.</param>
[Requires(Permission.ManageCustomers)]
[PausedInEmergency]
public sealed record CorrectPointsCommand(Guid Id, Guid CustomerId, long? Points, string? Reason) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"points:{Id}";
}

internal sealed class CorrectPointsCommandHandler(ICustomerRepository customers, PointsDesk points, IReadDb db, IAuditLog audit, ICurrentActor actor, TimeProvider clock) : ICommandHandler<CorrectPointsCommand, Guid>
{
    private const long Most = 1_000_000_000;

    public async Task<Result<Guid>> HandleAsync(CorrectPointsCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        RequestFingerprint.CheckId(checks, command.Id);
        checks.That(command.Points is not null and not 0 and >= -Most and <= Most, "points", "Enter how many points the customer gets, or a number below zero to take some away.");
        var reason = checks.Text(command.Reason, "reason", "The reason", 200);
        if (checks.Error is { } error)
        {
            return error;
        }

        if (!actor.Get().IsHuman)
        {
            return CustomerErrors.PeopleOnly;
        }

        if (await customers.LockAsync(command.CustomerId, ct) is not { } customer)
        {
            return CustomerErrors.NotFound;
        }

        if (await db.Query<PointMove>().SingleOrDefaultAsync(m => m.Id == command.Id, ct) is { } known)
        {
            return (known.CustomerId, known.Points, known.Reason) == (customer.Id, command.Points!.Value, reason) ? known.Id : RequestFingerprint.Reused;
        }

        if (command.Points < 0 && await points.GetBalanceAsync(customer.Id, ct) is var left && left + command.Points < 0)
        {
            return CustomerErrors.TooFewPoints(Math.Max(0, left));
        }

        customers.Add(PointMove.Correct(command.Id, customer.Id, command.Points!.Value, reason, actor.Get(), clock.GetUtcNow()));
        // The log names nobody, because it stays when the customer asks to be forgotten. The reason is with the points.
        audit.Record(new AuditEvent("customer.points_corrected", "Customer", customer.Id.ToString(), $"Changed the points of a customer by {command.Points}"));
        return command.Id;
    }
}
