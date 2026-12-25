using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Application.Outbox;
using AnyShop.Common.Application.Secrets;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Accounting.Domain.Invoices;
using AnyShop.Modules.Identity.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Accounting.Application.Invoices;

/// <summary>The connected account, and the providers that AnyShop can talk to.</summary>
[Requires(Permission.KeepBooks)]
public sealed record GetInvoiceAccountQuery : IQuery<InvoiceAccountResponse>;

/// <param name="CanKeepSecrets">False if the server has no key for secrets.</param>
public sealed record InvoiceAccountResponse(bool CanKeepSecrets, IReadOnlyList<ProviderEnvironment> Environments, IReadOnlyList<ProviderInfo> Providers, ConnectedAccount? Account);

/// <param name="CanRead">False if the key of the server changed.</param>
public sealed record ConnectedAccount(Guid Id, string Provider, string Name, string Environment, string UserName, string Form, string Series, bool CanRead, string? Problem);

/// <summary>Asks the provider which forms and series the shop has. The password is used once and not saved.</summary>
[OwnerOnly]
public sealed record FindInvoiceFormsCommand(string? Provider, ProviderEnvironment? Environment, string? UserName, string? Password) : ICommand<IReadOnlyList<InvoiceForm>>;

/// <summary>Connects an account. For one that the shop knows already, it changes the password or the series, and refused invoices are tried again.</summary>
/// <param name="Id">Chosen by the client, so it can repeat the command safely.</param>
[OwnerOnly]
[Confirmed]
[PausedInEmergency]
public sealed record ConnectInvoicesCommand(Guid Id, string? Provider, ProviderEnvironment? Environment, string? UserName, string? Password, string? Form, string? Series) : ICommand<Guid>;

[OwnerOnly]
[Confirmed]
public sealed record DisconnectInvoicesCommand : ICommand<bool>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => InvoiceLock.Account;
}

internal sealed class GetInvoiceAccountQueryHandler(IReadDb db, InvoiceAccounts accounts, InvoiceRules rules, ISecretBox secrets, Currency currency) : IQueryHandler<GetInvoiceAccountQuery, InvoiceAccountResponse>
{
    public async Task<Result<InvoiceAccountResponse>> HandleAsync(GetInvoiceAccountQuery query, CancellationToken ct)
    {
        var account = await db.Query<InvoiceAccount>().SingleOrDefaultAsync(a => a.RemovedAt == null, ct);
        return new InvoiceAccountResponse(secrets.IsReady, rules.Environments, [.. accounts.All.Select(p => p.Info).Where(p => p.Currency == currency.Code)],
            account is null ? null : new ConnectedAccount(account.Id, account.Provider, accounts.Find(account.Provider)?.Info.Name ?? account.Provider, account.Environment, account.UserName, account.Form,
                account.Series, accounts.Open(account) is not null, account.Problem));
    }
}

/// <summary>Asks the provider with a password that somebody just typed.</summary>
internal sealed class ProviderDoor(InvoiceAccounts accounts, InvoiceRules rules, ISecretBox secrets, Currency currency)
{
    public async Task<Result<(IInvoiceProvider Provider, ProviderAccount Account, IReadOnlyList<InvoiceForm> Forms)>> KnockAsync(
        string? key, ProviderEnvironment? environment, string? userName, string? password, CancellationToken ct)
    {
        if (accounts.Find(key) is not { } provider)
        {
            return InvoiceErrors.UnknownProvider;
        }

        if (!secrets.IsReady)
        {
            return InvoiceErrors.NoKey;
        }

        if (provider.Info.Currency != currency.Code)
        {
            return Error.Conflict("wrong_currency", $"{provider.Info.Name} only works in its own country, and this shop calculates in {currency.Code}.");
        }

        var checks = new InputChecks();
        checks.That(environment is { } e && rules.Environments.Contains(e), "environment", "Choose the practice system or the real one.");
        var name = checks.Text(userName, "userName", "The user name", 50);
        // It becomes a part of an address.
        checks.That(name.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.' or '@') && name.Any(char.IsAsciiLetterOrDigit), "userName", "This name has letters that no user name has. Copy it again.");
        checks.That(password is { Length: > 0 and <= 200 } && !password.Contains('\0'), "password", "Enter the password, at most 200 characters.");
        if (checks.Error is { } error)
        {
            return error;
        }

        var account = new ProviderAccount(environment!.Value, name, password!);
        return await provider.GetFormsAsync(account, ct) switch
        {
            { Value: { Count: > 0 } forms } => (provider, account, forms),
            { Value: not null } => Error.InvalidField("userName", $"The password is right, but {provider.Info.Name} has no series of invoices for this shop yet. Register one there first."),
            { Refusal: { } why } => Error.InvalidField("password", $"{provider.Info.Name} says: {why}"),
            _ => InvoiceErrors.NoAnswer,
        };
    }
}

internal sealed class FindInvoiceFormsCommandHandler(ProviderDoor door) : ICommandHandler<FindInvoiceFormsCommand, IReadOnlyList<InvoiceForm>>
{
    public async Task<Result<IReadOnlyList<InvoiceForm>>> HandleAsync(FindInvoiceFormsCommand command, CancellationToken ct)
    {
        var opened = await door.KnockAsync(command.Provider, command.Environment, command.UserName, command.Password, ct);
        return opened.IsSuccess ? Result.From(opened.Value.Forms) : opened.Error;
    }
}

internal sealed class ConnectInvoicesCommandHandler(
    ProviderDoor door, IInvoiceRepository invoices, IReadDb db, ISecretBox secrets, IOutbox outbox, InvoiceLane lane, IUnitOfWork unitOfWork, IAuditLog audit, TimeProvider clock) : ICommandHandler<ConnectInvoicesCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(ConnectInvoicesCommand command, CancellationToken ct)
    {
        // A password that does not work is found now, and not with the first sale. It happens before the transaction.
        var opened = await door.KnockAsync(command.Provider, command.Environment, command.UserName, command.Password, ct);
        if (!opened.IsSuccess)
        {
            return opened.Error;
        }

        var (provider, account, forms) = opened.Value;
        if (forms.FirstOrDefault(f => f.Form == command.Form && f.Series == command.Series) is not { } form)
        {
            return Error.InvalidField("series", "Choose one of the series that the provider has for this shop.");
        }

        return await unitOfWork.InTransactionAsync<Guid>(InvoiceLock.Account, async () =>
        {
            var known = await invoices.FindAccountAsync(provider.Info.Key, account.Environment.ToString(), account.UserName, ct);
            if (await invoices.FindAccountAsync(ct) is { } current && current != known)
            {
                return InvoiceErrors.Connected;
            }

            if (known is not null)
            {
                // Also one that was disconnected: its invoices can go on.
                known.Change(form.Form, form.Series, secrets.Close(InvoiceWork.PurposeOf(known.Id), account.Password));
                foreach (var open in await db.Query<Invoice>().Where(i => i.AccountId == known.Id && (i.Status == InvoiceStatus.Waiting || i.Status == InvoiceStatus.Refused)).Select(i => new { i.Id, i.Status }).ToListAsync(ct))
                {
                    if (open.Status == InvoiceStatus.Waiting)
                    {
                        await outbox.WakeAsync(InvoiceWork.Issue, open.Id, ct);
                    }
                    else
                    {
                        // Most likely, the series of the last year or a used-up range was the reason.
                        outbox.Add(InvoiceWork.Again, open.Id);
                    }
                }

                lane.Open();
                audit.Record(new AuditEvent("invoices.changed", "InvoiceAccount", known.Id.ToString(), $"Changed the account for electronic invoices at {provider.Info.Name}: series {form.Series}"));
                return known.Id;
            }

            if (command.Id == Guid.Empty || await db.Query<InvoiceAccount>().AnyAsync(a => a.Id == command.Id, ct))
            {
                return Error.InvalidField("id", "Send a new ID.");
            }

            invoices.Add(InvoiceAccount.Connect(command.Id, provider.Info.Key, account.Environment.ToString(), account.UserName, form.Form, form.Series,
                secrets.Close(InvoiceWork.PurposeOf(command.Id), account.Password), clock.GetUtcNow()));
            audit.Record(new AuditEvent("invoices.connected", "InvoiceAccount", command.Id.ToString(), $"Connected {provider.Info.Name} for electronic invoices ({account.Environment}): series {form.Series}"));
            return command.Id;
        }, ct);
    }
}

internal sealed class DisconnectInvoicesCommandHandler(IInvoiceRepository invoices, IAuditLog audit, TimeProvider clock) : ICommandHandler<DisconnectInvoicesCommand, bool>
{
    public async Task<Result<bool>> HandleAsync(DisconnectInvoicesCommand command, CancellationToken ct)
    {
        if (await invoices.FindAccountAsync(ct) is { } account)
        {
            account.Remove(clock.GetUtcNow());
            audit.Record(new AuditEvent("invoices.disconnected", "InvoiceAccount", account.Id.ToString(), "Disconnected the provider of electronic invoices"));
        }

        return true;
    }
}
