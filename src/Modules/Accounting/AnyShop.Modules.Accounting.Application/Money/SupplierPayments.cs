using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Accounting.Application.Expenses;
using AnyShop.Modules.Accounting.Contracts;
using AnyShop.Modules.Accounting.Domain;
using AnyShop.Modules.Configuration.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Accounting.Application.Money;

internal sealed class SupplierPayments(MoneyDesk desk, IReadDb db, IUnitOfWork unitOfWork, ICurrentAccess access, IEmergency emergency, ISettings settings, TimeProvider clock) : ISupplierPayments
{
    public async Task<Result> PayAsync(
        Guid id, Guid? supplierId, string? supplier, decimal amount, PaymentSource source, Guid? cashShiftId, string? document, CancellationToken ct)
    {
        if (!access.Get().Has(Permission.PaySuppliers) && !access.Get().Has(Permission.KeepBooks))
        {
            return Error.Forbidden("Your role may not pay suppliers. Choose to pay later, and somebody else pays.");
        }

        if (await emergency.IsStoppedAsync(ct))
        {
            // The goods can still arrive now and be paid later.
            return AccessErrors.Stopped;
        }

        if (source == PaymentSource.Drawer && cashShiftId is null)
        {
            return BookErrors.NoDrawer;
        }

        await unitOfWork.LockAsync(BookLock.Key, ct);
        var today = (await BusinessCalendar.LoadAsync(settings, ct)).DayOf(clock.GetUtcNow());
        var saved = await desk.WriteAsync(id, today, MoneyMoveKind.SupplierPayment, amount, fee: 0, Enum.Parse<PaidFrom>(source.ToString()), supplierId, supplier,
            source == PaymentSource.Drawer ? cashShiftId : null, text: null, document, RequestFingerprint.Of(new { Receipt = id }), ct);
        return saved.IsSuccess ? Result.Success : saved.Error;
    }

    public async Task<IReadOnlyDictionary<Guid, decimal>> GetPaidAsync(CancellationToken ct) =>
        await db.Query<MoneyMove>().Where(m => m.SupplierId != null).GroupBy(m => m.SupplierId!.Value)
            .Select(g => new { g.Key, Paid = g.Sum(m => m.Kind == MoneyMoveKind.SupplierPayment ? m.Amount : -m.Amount) }).ToDictionaryAsync(g => g.Key, g => g.Paid, ct);

    public async Task<IReadOnlyList<SupplierPayment>> GetAsync(Guid supplierId, CancellationToken ct) =>
        await db.Query<MoneyMove>().Where(m => m.SupplierId == supplierId).OrderBy(m => m.CreatedAt)
            .Select(m => new SupplierPayment(m.Id, m.Day, m.Kind == MoneyMoveKind.SupplierPayment ? m.Amount : -m.Amount, m.PaidFrom!.Value.ToString(), m.Text, m.Document, m.CreatedAt,
                m.ReversesId == null && !db.Query<MoneyMove>().Any(r => r.ReversesId == m.Id))).ToListAsync(ct);
}
