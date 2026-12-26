using AnyShop.Common.Application;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Payments.Application.CashShifts;
using AnyShop.Modules.Payments.Application.GiftCards;
using AnyShop.Modules.Payments.Contracts;
using AnyShop.Modules.Payments.Domain;
using AnyShop.Modules.Payments.Domain.CashShifts;
using AnyShop.Modules.Payments.Domain.Gateways;
using AnyShop.Modules.Payments.Domain.GiftCards;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Payments.Application;

internal sealed class PaymentService(
    IPaymentRepository payments, ICashShiftRepository shifts, ShiftFinder drawers, IGiftCardRepository cards, GiftCardDesk giftCards, IReadDb db, IUnitOfWork unitOfWork, ICurrentActor currentActor,
    ICurrentAccess access, DailyRefunds daily, OriginalSource source, TimeProvider clock) : IPayments
{
    public async Task<Result<OrderBalance>> RecordSaleAsync(SalePayment payment, CancellationToken ct)
    {
        if (payment.Cash > 0 && payment.CashReceived < payment.Cash)
        {
            return PaymentErrors.CashReceivedTooSmall(payment.Cash);
        }

        var (actor, now) = (currentActor.Get(), clock.GetUtcNow());
        if (payment.ExchangeCredit > 0)
        {
            payments.Add(Payment.Exchange(payment.OrderId, payment.ExchangeCredit, actor, now));
        }

        Guid? shiftId = null;
        if (payment.Cash > 0)
        {
            var shift = await drawers.KeepOpenAsync(payment.LocationId, payment.CashShiftId, ct);
            if (!shift.IsSuccess)
            {
                return shift.Error;
            }

            payments.Add(Payment.Cash(payment.OrderId, payment.Cash, payment.CashReceived, shift.Value.Id, actor, now));
            shiftId = shift.Value.Id;
        }
        else if (payment.Transfer is not null)
        {
            // It needs no drawer, so it also works without a shift.
            var shift = await drawers.KeepOpenAsync(payment.LocationId, payment.CashShiftId, ct);
            shiftId = shift.IsSuccess ? shift.Value.Id : null;
        }

        if (payment.Transfer is { } transfer)
        {
            AddTransfer(payment.OrderId, transfer, shiftId, now);
        }

        if (payment.GiftCards is { Count: > 0 } parts)
        {
            var taken = await giftCards.TakeAsync(parts, ct);
            if (!taken.IsSuccess)
            {
                return taken.Error;
            }

            foreach (var (card, amount) in taken.Value)
            {
                var paid = Payment.GiftCard(payment.OrderId, amount, actor, now);
                payments.Add(paid);
                cards.Add(GiftCardMove.Spent(paid, card.Id));
            }
        }

        await unitOfWork.SaveChangesAsync(ct);
        return await GetBalanceAsync(payment.OrderId, ct);
    }

    public async Task<OfflineCash> RecordOfflineSaleAsync(SalePayment payment, DateTimeOffset paidAt, CancellationToken ct)
    {
        var shift = payment.CashShiftId is { } id ? await shifts.KeepOpenAsync(id, ct) : null;
        var kind = shift is null || shift.LocationId != payment.LocationId || shift.ClosedAt < paidAt ? OfflineCash.NoShift
            : shift.IsOpen ? OfflineCash.InShift
            : OfflineCash.ShiftClosed;
        var openShiftId = kind == OfflineCash.InShift ? shift!.Id : (Guid?)null;
        if (payment.Cash > 0)
        {
            payments.Add(Payment.Cash(payment.OrderId, payment.Cash, payment.CashReceived, openShiftId, currentActor.Get(), paidAt,
                countedInShiftId: kind == OfflineCash.ShiftClosed ? shift!.Id : null));
        }

        if (payment.Transfer is { } transfer)
        {
            AddTransfer(payment.OrderId, transfer, openShiftId, paidAt);
        }

        await unitOfWork.SaveChangesAsync(ct);
        return payment.Cash > 0 ? kind : OfflineCash.InShift;
    }

    private void AddTransfer(Guid orderId, SaleTransfer transfer, Guid? shiftId, DateTimeOffset at)
    {
        var payment = Payment.Transfer(Guid.CreateVersion7(), orderId, transfer.Amount, currentActor.Get(), at, shiftId);
        payments.Add(payment);
        if (transfer.Reference is not null)
        {
            payments.Add(new TransferReference(payment.Id, transfer.Reference));
        }
    }

    public async Task<Result<OrderBalance>> RecordTransferAsync(Guid id, Guid orderId, decimal amount, string? reference, CancellationToken ct)
    {
        if (await payments.FindAsync(id, ct) is not { } existing)
        {
            payments.Add(Payment.Transfer(id, orderId, amount, currentActor.Get(), clock.GetUtcNow()));
            if (reference is not null)
            {
                payments.Add(new TransferReference(id, reference));
            }

            await unitOfWork.SaveChangesAsync(ct);
        }
        else if ((existing.OrderId, existing.Method, existing.Amount, (await payments.FindReferenceAsync(id, ct))?.Text)
            != (orderId, PaymentMethod.BankTransfer, amount, reference))
        {
            return RequestFingerprint.Reused;
        }

        return await GetBalanceAsync(orderId, ct);
    }

    public async Task<OrderBalance> RecordCashOnDeliveryAsync(Guid orderId, decimal amount, CancellationToken ct, Actor? actor = null)
    {
        payments.Add(Payment.CashOnDelivery(orderId, amount, actor ?? currentActor.Get(), clock.GetUtcNow()));
        await unitOfWork.SaveChangesAsync(ct);
        return await GetBalanceAsync(orderId, ct);
    }

    public async Task<OrderBalance> GetBalanceAsync(Guid orderId, CancellationToken ct) =>
        new(await db.Query<Payment>().Where(p => p.OrderId == orderId).SumAsync(p => p.Amount, ct),
            await db.Query<Refund>().Where(r => r.OrderId == orderId).SumAsync(r => r.Amount, ct));

    public Task<decimal> GetPaidBackAsync(Guid orderId, CancellationToken ct) =>
        db.Query<Refund>().Where(r => r.OrderId == orderId && r.Method != PaymentMethod.Exchange).SumAsync(r => r.Amount, ct);

    public async Task<Result<OrderBalance>> RefundAsync(ReturnRefund refund, CancellationToken ct)
    {
        // Looked at before anything is locked, only to know whether a drawer is needed. The real split comes under the lock.
        var cash = refund.OnlyGiftCards ? 0 : (await SplitRefundAsync(refund.OrderId, refund.Cash, ct, refund.ExchangeCredit)).Rest;
        CashShift? shift = null;
        if (cash > 0)
        {
            var found = await drawers.LockAsync(refund.LocationId, refund.CashShiftId, ct);
            if (!found.IsSuccess)
            {
                return found.Error;
            }

            shift = found.Value;
            var expected = (await shifts.GetCashFlowAsync(shift, ct)).Expected;
            if (expected < cash)
            {
                return CashShiftErrors.NotEnoughCash(expected);
            }

            var withinLimit = await daily.CheckAsync(cash, ct);
            if (!withinLimit.IsSuccess)
            {
                return withinLimit.Error;
            }
        }

        var account = await payments.LockAccountAsync(refund.OrderId, ct);
        var pool = (await giftCards.GetBoundAsync(refund.OrderId, ct)).ToList();
        var bound = pool.Sum(c => c.Amount);
        // What goods pay for other goods comes out of the cards first, and stays bound to them there.
        GiftCardDesk.TakeFirst(pool, refund.ExchangeCredit);
        var toCards = GiftCardDesk.TakeFirst(pool, refund.Cash);
        if (refund.Cash - toCards.Sum(c => c.Amount) is var rest && !refund.OnlyGiftCards && rest != cash)
        {
            return PaymentErrors.RefundChanged;
        }

        // All refunds of the order count together, so splitting a return does not get around the limit.
        if (cash > 0 && account.RefundedIn(PaymentMethod.Cash) + cash > access.Get().MaxRefund)
        {
            return PaymentErrors.RefundOverRole(access.Get().MaxRefund!.Value);
        }

        // What the customer takes other goods for is not paid out, but it uses up the same money.
        var most = Math.Max(0, await source.GetCashAsync(refund.OrderId, account, ct) - Math.Max(0, refund.ExchangeCredit - bound));
        if (cash > most && refund.Cash + refund.ExchangeCredit <= account.Left)
        {
            return PaymentErrors.OriginalSource(most);
        }

        if (cash > 0 && await source.GetOwnTransfersAsync(refund.OrderId, ct) is var own and > 0
            && account.RefundedIn(PaymentMethod.Cash) + cash > Math.Max(0, account.Paid - own - await giftCards.GetReceivedAsync(refund.OrderId, ct)))
        {
            return PaymentErrors.OwnTransfer;
        }

        var (actor, now) = (currentActor.Get(), clock.GetUtcNow());
        await cards.LockAsync([.. toCards.Select(c => c.CardId)], ct);
        foreach (var (cardId, amount) in toCards.GroupBy(c => c.CardId).Select(g => new CardMoney(g.Key, g.Sum(c => c.Amount))))
        {
            var back = account.Refund(refund.ReturnId, PaymentMethod.GiftCard, amount, cashShiftId: null, actor, now);
            if (!back.IsSuccess)
            {
                return back.Error;
            }

            payments.Add(back.Value);
            cards.Add(GiftCardMove.GivenBack(back.Value, cardId));
        }

        foreach (var (method, amount) in new[] { (PaymentMethod.Exchange, refund.ExchangeCredit), (PaymentMethod.Cash, cash) })
        {
            if (amount == 0)
            {
                continue;
            }

            var part = account.Refund(refund.ReturnId, method, amount, method == PaymentMethod.Cash ? shift!.Id : null, actor, now);
            if (!part.IsSuccess)
            {
                return part.Error;
            }

            payments.Add(part.Value);
        }

        await unitOfWork.SaveChangesAsync(ct);
        return new OrderBalance(account.Paid, account.Refunded);
    }

    public async Task<bool> RefundByCollectorAsync(Guid orderId, Guid returnId, decimal amount, CancellationToken ct)
    {
        var account = await payments.LockAccountAsync(orderId, ct);
        if (!await CanCollectorRefundAsync(orderId, amount, ct) || account.Refund(returnId, PaymentMethod.CashOnDelivery, amount, cashShiftId: null, currentActor.Get(), clock.GetUtcNow()) is not { IsSuccess: true } refund)
        {
            return false;
        }

        payments.Add(refund.Value);
        await unitOfWork.SaveChangesAsync(ct);
        return true;
    }

    public async Task<bool> CanCollectorRefundAsync(Guid orderId, decimal amount, CancellationToken ct) =>
        amount > 0 && amount <= await db.Query<Payment>().Where(p => p.OrderId == orderId && p.Method == PaymentMethod.CashOnDelivery).SumAsync(p => p.Amount, ct)
            - await db.Query<Refund>().Where(r => r.OrderId == orderId && r.Method == PaymentMethod.CashOnDelivery).SumAsync(r => r.Amount, ct);

    public async Task<RefundSplit> SplitRefundAsync(Guid orderId, decimal amount, CancellationToken ct, decimal exchangeCredit = 0)
    {
        var pool = (await giftCards.GetBoundAsync(orderId, ct)).ToList();
        GiftCardDesk.TakeFirst(pool, exchangeCredit);
        var back = GiftCardDesk.TakeFirst(pool, amount);
        var ids = back.ConvertAll(c => c.CardId);
        var names = await db.Query<GiftCard>().Where(c => ids.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.LastFour, ct);
        return new RefundSplit([.. back.GroupBy(c => c.CardId).Select(g => new GiftCardShare(names[g.Key], g.Sum(c => c.Amount)))], amount - back.Sum(c => c.Amount));
    }

    public async Task<OrderMoney> GetMoneyAsync(Guid orderId, CancellationToken ct) =>
        new(
            await db.Query<Payment>().Where(p => p.OrderId == orderId).OrderBy(p => p.Id)
                .Select(p => new PaymentInfo(p.Id, p.OrderId, p.Method.ToString(), p.Amount, p.CashReceived,
                    db.Query<TransferReference>().Where(r => r.PaymentId == p.Id).Select(r => r.Text).SingleOrDefault()
                        ?? db.Query<GatewayPayment>().Where(g => g.Id == p.Id).Select(g => g.Number).SingleOrDefault()
                        ?? db.Query<GiftCardMove>().Where(m => m.Id == p.Id).Select(m => "…" + db.Query<GiftCard>().Single(c => c.Id == m.GiftCardId).LastFour).SingleOrDefault(), p.CreatedAt, p.Actor)).ToListAsync(ct),
            await db.Query<Refund>().Where(r => r.OrderId == orderId).OrderBy(r => r.Id)
                .Select(r => new RefundInfo(r.Id, r.ReturnId, r.Method.ToString(), r.Amount, r.CreatedAt, r.Actor)).ToListAsync(ct));
}
