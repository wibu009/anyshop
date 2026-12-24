using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Accounting.Contracts;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Inventory.Domain.GoodsReceipts;
using AnyShop.Modules.Inventory.Domain.Suppliers;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Inventory.Application.Suppliers.SupplierAccounts;

/// <summary>What the shop owes to each supplier. It shows what goods cost.</summary>
[Requires(Permission.PaySuppliers, Permission.KeepBooks)]
public sealed record GetSupplierDebtsQuery : IQuery<IReadOnlyList<SupplierDebt>>;

/// <param name="Owed">Negative if the supplier owes money to the shop.</param>
public sealed record SupplierDebt(Guid SupplierId, decimal Bought, decimal SentBack, decimal Paid, decimal Owed);

/// <summary>Everything between the shop and one supplier, the newest first.</summary>
[Requires(Permission.PaySuppliers, Permission.KeepBooks)]
public sealed record GetSupplierAccountQuery(Guid SupplierId) : IQuery<SupplierAccountResponse>;

public sealed record SupplierAccountResponse(Guid Id, string Name, DateOnly Today, decimal Owed, IReadOnlyList<SupplierEntry> Entries);

/// <param name="Kind">Receipt, Return or Payment.</param>
/// <param name="Change">What it did to the debt.</param>
/// <param name="PaidFrom">Only for payments.</param>
/// <param name="CanReverse">Only for payments.</param>
/// <param name="Balance">What the shop owed after it.</param>
public sealed record SupplierEntry(Guid Id, string Kind, DateOnly Day, string? Document, string? Text, string? PaidFrom, decimal Change, decimal Balance, bool CanReverse = false);

internal sealed class GetSupplierDebtsQueryHandler(SupplierLedger ledger, ICurrentAccess access) : IQueryHandler<GetSupplierDebtsQuery, IReadOnlyList<SupplierDebt>>
{
    internal static readonly Error WholeShop = Error.Forbidden("The books are about the whole shop. Only somebody who works at all locations can see them.");

    public async Task<Result<IReadOnlyList<SupplierDebt>>> HandleAsync(GetSupplierDebtsQuery query, CancellationToken ct) =>
        // Suppliers belong to the whole shop, like the books.
        !access.Get().Has(Permission.PaySuppliers) && access.Get().LocationIds is not null ? WholeShop : Result.From(await ledger.GetDebtsAsync(ct));
}

/// <summary>Goods that arrived, minus goods that went back, minus payments (rule 11.10).</summary>
internal sealed class SupplierLedger(IReadDb db, ISupplierPayments payments, Currency currency) : IOpenDebts
{
    /// <summary>What a supplier owes the shop does not hide what the shop owes another one.</summary>
    public async Task<OpenDebt> GetAsync(CancellationToken ct) => new("ShopOwesSuppliers", (await GetDebtsAsync(ct)).Sum(d => Math.Max(0, d.Owed)));

    public async Task<IReadOnlyList<SupplierDebt>> GetDebtsAsync(CancellationToken ct)
    {
        var decimals = currency.Decimals;
        var bought = await db.Query<GoodsReceipt>().Where(r => r.SupplierId != null && r.PaidFrom != null).SelectMany(r => r.Lines, (r, l) => new { r.SupplierId, l.Quantity, l.UnitCost })
            .GroupBy(l => l.SupplierId!.Value).Select(g => new { g.Key, Sum = g.Sum(l => Math.Round(l.Quantity * l.UnitCost, decimals)) }).ToDictionaryAsync(g => g.Key, g => g.Sum, ct);
        var back = await db.Query<SupplierReturn>().GroupBy(r => r.SupplierId).Select(g => new { g.Key, Sum = g.Sum(r => r.Credit) }).ToDictionaryAsync(g => g.Key, g => g.Sum, ct);
        var paid = await payments.GetPaidAsync(ct);
        List<SupplierDebt> debts =
        [
            .. bought.Keys.Union(back.Keys).Union(paid.Keys).Select(id => new SupplierDebt(id, bought.GetValueOrDefault(id), back.GetValueOrDefault(id), paid.GetValueOrDefault(id),
                bought.GetValueOrDefault(id) - back.GetValueOrDefault(id) - paid.GetValueOrDefault(id))),
        ];
        return debts;
    }
}

internal sealed class GetSupplierAccountQueryHandler(IReadDb db, ISupplierPayments payments, ISettings settings, ICurrentAccess access, Currency currency, TimeProvider clock) : IQueryHandler<GetSupplierAccountQuery, SupplierAccountResponse>
{
    public async Task<Result<SupplierAccountResponse>> HandleAsync(GetSupplierAccountQuery query, CancellationToken ct)
    {
        // Suppliers belong to the whole shop, like the books.
        if (!access.Get().Has(Permission.PaySuppliers) && access.Get().LocationIds is not null)
        {
            return GetSupplierDebtsQueryHandler.WholeShop;
        }

        if (await db.Query<Supplier>().SingleOrDefaultAsync(s => s.Id == query.SupplierId, ct) is not { } supplier)
        {
            return SupplierErrors.NotFound;
        }

        var calendar = await BusinessCalendar.LoadAsync(settings, ct);
        var receipts = await db.Query<GoodsReceipt>().Include(r => r.Lines).Where(r => r.SupplierId == supplier.Id && r.PaidFrom != null).ToListAsync(ct);
        var returns = await db.Query<SupplierReturn>().Where(r => r.SupplierId == supplier.Id).ToListAsync(ct);
        var balance = 0m;
        var entries = receipts.Select(r => (At: r.CreatedAt, Entry: new SupplierEntry(r.Id, "Receipt", calendar.DayOf(r.CreatedAt), r.SupplierReference, null, null, r.Lines.Sum(l => currency.Round(l.Quantity * l.UnitCost)), 0)))
            .Concat(returns.Select(r => (At: r.CreatedAt, Entry: new SupplierEntry(r.Id, "Return", calendar.DayOf(r.CreatedAt), null, r.Note, null, -r.Credit, 0))))
            .Concat((await payments.GetAsync(supplier.Id, ct)).Select(p => (At: p.CreatedAt, Entry: new SupplierEntry(p.Id, "Payment", p.Day, p.Document, p.Text, p.PaidFrom, -p.Amount, 0, p.CanReverse))))
            .OrderBy(e => e.At).Select(e => e.Entry with { Balance = balance += e.Entry.Change }).ToList();
        entries.Reverse();
        return new SupplierAccountResponse(supplier.Id, supplier.Name, calendar.DayOf(clock.GetUtcNow()), balance, entries);
    }
}

internal sealed class SupplierNames(IReadDb db) : ISupplierNames
{
    public Task<string?> FindAsync(Guid supplierId, CancellationToken ct) => db.Query<Supplier>().Where(s => s.Id == supplierId).Select(s => (string?)s.Name).SingleOrDefaultAsync(ct);
}
