using System.Buffers.Text;
using System.Security.Cryptography;
using AnyShop.Common.Application;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Orders.Domain.Tables;
using AnyShop.Modules.Orders.Domain.Tabs;

namespace AnyShop.Modules.Orders.Application.Tables;

/// <summary>The codes of a location, to print them.</summary>
[Requires(Permission.PrepareConfiguration)]
public sealed record GetTableCodesQuery(Guid LocationId) : IQuery<IReadOnlyList<TableCodeResponse>>;

/// <param name="Path">Where the code leads, below the address of the shop.</param>
public sealed record TableCodeResponse(Guid Id, string Name, string Path);

internal sealed class GetTableCodesQueryHandler(ITableRepository tables, IInventory inventory) : IQueryHandler<GetTableCodesQuery, IReadOnlyList<TableCodeResponse>>
{
    public async Task<Result<IReadOnlyList<TableCodeResponse>>> HandleAsync(GetTableCodesQuery query, CancellationToken ct)
    {
        var location = await inventory.CheckLocationAsync(query.LocationId, ct);
        return location.IsSuccess
            ? Result.From<IReadOnlyList<TableCodeResponse>>([.. (await tables.GetCodesAsync(query.LocationId, ct)).Select(c => new TableCodeResponse(c.Id, c.Name, $"/table/{c.Code}"))])
            : location.Error;
    }
}

/// <summary>Makes a code for every table that has none. Safe to repeat.</summary>
[Requires(Permission.PrepareConfiguration)]
public sealed record MakeTableCodesCommand(Guid LocationId, List<string?>? Names) : ICommand<int>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"table-codes:{LocationId}";
}

internal sealed class MakeTableCodesCommandHandler(ITableRepository tables, TableDesk desk, IInventory inventory, IAuditLog audit, TimeProvider clock) : ICommandHandler<MakeTableCodesCommand, int>
{
    private const int Most = 300;

    public async Task<Result<int>> HandleAsync(MakeTableCodesCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        checks.That(command.Names is { Count: > 0 and <= Most }, "names", $"Name 1 to {Most} tables.");
        checks.That(command.Names?.TrueForAll(n => n is not null && n.Trim().Length is > 0 and <= 40 && !n.Contains('\0')) != false, "names", "The name of a table has 1 to 40 letters.");
        if (checks.Error is { } error)
        {
            return error;
        }

        var location = await inventory.CheckLocationAsync(command.LocationId, ct);
        if (!location.IsSuccess)
        {
            return location.Error;
        }

        if (!await desk.IsOnAsync(ct))
        {
            return TableErrors.Off;
        }

        var known = await tables.GetCodesAsync(command.LocationId, ct);
        var missing = command.Names!.Select(n => n!.Trim()).DistinctBy(Tab.KeyOf).Where(n => known.All(c => c.NameKey != Tab.KeyOf(n))).ToList();
        if (known.Count + missing.Count > Most)
        {
            checks.That(false, "names", $"A location can have at most {Most} tables with a code.");
            return checks.Error!;
        }

        foreach (var name in missing)
        {
            tables.Add(TableCode.Create(command.LocationId, name, Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(12)), clock.GetUtcNow()));
        }

        if (missing.Count > 0)
        {
            audit.Record(new AuditEvent("table_codes.made", "Location", command.LocationId.ToString(), $"Made codes for {missing.Count} tables"));
        }

        return missing.Count;
    }
}

/// <summary>Ends a code, so the printed one does nothing any more, and forgets what waits for an answer. Make a new one for the table if it needs one. Safe to repeat.</summary>
[Requires(Permission.PrepareConfiguration)]
public sealed record EndTableCodeCommand(Guid Id) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"table-code:{Id}";
}

internal sealed class EndTableCodeCommandHandler(ITableRepository tables, IUnitOfWork unitOfWork, IAuditLog audit, ICurrentAccess access, TimeProvider clock) : ICommandHandler<EndTableCodeCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(EndTableCodeCommand command, CancellationToken ct)
    {
        if (await tables.FindCodeAsync(command.Id, ct) is not { } code || !access.Get().CanUse(code.LocationId))
        {
            return TableErrors.CodeNotFound;
        }

        if (code.EndedAt is null)
        {
            // What somebody sends right now arrives before, or finds no code any more.
            await unitOfWork.LockAsync(TableDesk.LockOf(code.Code), ct);
            code.End(clock.GetUtcNow());
            await tables.ForgetWaitingAsync(code.Id, ct);
            audit.Record(new AuditEvent("table_code.ended", "TableCode", code.Id.ToString(), $"Ended the code of the table \"{code.Name}\""));
        }

        return code.Id;
    }
}
