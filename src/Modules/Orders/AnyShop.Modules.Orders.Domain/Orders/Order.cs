using System.Collections.ObjectModel;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Orders.Domain.Online;
using AnyShop.Modules.Orders.Domain.Returns;
using AnyShop.Modules.Orders.Domain.Rules;

namespace AnyShop.Modules.Orders.Domain.Orders;

public sealed class Order
{
    /// <summary>So many devices of one account can have the page of an order open.</summary>
    private const int MostDevices = 10;
    private readonly List<OrderLine> _lines = [];
    private readonly List<OrderRule> _rules = [];
    private readonly List<OrderNews> _news = [];

    private Order()
    {
    }

    public Guid Id { get; private set; }
    public string Number { get; private set; } = null!;
    public OrderChannel Channel { get; private set; }
    public Guid LocationId { get; private set; }
    public OrderStatus Status { get; private set; }

    /// <summary>What the shop owes the customer. It follows from the money and the goods, like the payment status.</summary>
    public decimal Owed { get; private set; }

    /// <summary>Who bought it at the counter, if the shop knows. An online order has its contact instead.</summary>
    public Guid? CustomerId { get; private set; }

    /// <summary>The points that this customer used for it (rule 7.10).</summary>
    public long PointsSpent { get; private set; }

    /// <summary>What they took off the price.</summary>
    public decimal PointsDiscount { get; private set; }

    /// <summary>What the customer still has to pay for goods that are gone already. Only for a known customer at the counter.</summary>
    public decimal Due { get; private set; }
    public PaymentStatus PaymentStatus { get; private set; }
    public FulfillmentStatus FulfillmentStatus { get; private set; }
    public string Currency { get; private set; } = null!;
    public decimal Total { get; private set; }
    public bool PricesIncludeTax { get; private set; }
    public string? DiscountReason { get; private set; }
    public DateTimeOffset? ReturnableUntil { get; private set; }

    /// <summary>The goods that came back in the same exchange (rule 7.4).</summary>
    public Guid? ExchangeReturnId { get; private set; }

    /// <summary>The rest is only for orders from the web shop.</summary>
    public DeliveryMethod? Delivery { get; private set; }
    public PaymentChoice? PaymentChoice { get; private set; }
    public decimal DeliveryFee { get; private set; }

    /// <summary>What the customer pays in advance. The rest is due when the goods are handed over (rule 5.25). 0 without a deposit.</summary>
    public decimal Deposit { get; private set; }

    /// <summary>That much money is there. It follows from the payments.</summary>
    public bool IsDepositPaid { get; private set; }

    /// <summary>The order waits for goods that should come on this day (rule 5.26).</summary>
    public DateOnly? WaitsFor { get; private set; }

    /// <summary>What has to be paid before the goods leave.</summary>
    public decimal InAdvance => Deposit > 0 ? Deposit : PaymentChoice is null or Domain.Online.PaymentChoice.OnReceipt ? 0 : Total;

    /// <summary>Without the money, the order expires at this moment (rule 5.4). Empty once money arrived.</summary>
    public DateTimeOffset? PayBefore { get; private set; }

    /// <summary>
    /// The days on which the goods should arrive, or be ready to be picked up. A new date replaces the old one. Empty for a
    /// counter sale.
    /// </summary>
    public DateOnly? ArriveFrom { get; private set; }
    public DateOnly? ArriveUntil { get; private set; }

    /// <summary>When an order without any payment ends, unless a person in the shop keeps it or sends it.</summary>
    public DateTimeOffset? ConfirmBefore { get; private set; }

    /// <summary>How many days the customer has to bring goods back, copied when ordering.</summary>
    public int ReturnDays { get; private set; }

    /// <summary>The hash of the secret in the customer's link (rule 10.1).</summary>
    public string? TrackingHash { get; private set; }

    /// <summary>Empty for a counter sale.</summary>
    public OrderSource? Source { get; private set; }

    /// <summary>The customer left an email address with the order.</summary>
    public bool TellsCustomer { get; private set; }

    /// <summary>The secret of the link, encrypted, for the first message. Only the message keeps it.</summary>
    public string? SealedToken { get; private set; }

    /// <summary>The money that the customer got back until now, as the messages say it. Goods that paid for others are not in it.</summary>
    public decimal PaidBack { get; private set; }

    /// <summary>The same for a link that somebody got with the order number and the phone number. It can look, but not cancel.</summary>
    public string? FoundTrackingHash { get; private set; }

    /// <summary>The account of the customer in the web shop, if they were signed in or took the order there later (rule 10.12).</summary>
    public Guid? AccountId { get; private set; }

    /// <summary>The hashes of the links of the devices that opened it from the account. They can do as much as the first one.</summary>
    public List<string> AccountTrackingHashes { get; private set; } = [];

    /// <summary>A carrier has the goods. They left the stock, but the customer does not have them yet.</summary>
    public bool IsOnTheWay { get; private set; }

    /// <summary>A carrier was asked to come for the goods, which are still in the shop. Until that is cancelled, nothing else can happen to them.</summary>
    public bool IsBooked { get; private set; }

    /// <summary>The carrier whose fee the customer paid, if the shop asked one.</summary>
    public Guid? CarrierId { get; private set; }

    /// <summary>When the customer got the goods. Reports count the sale on this day.</summary>
    public DateTimeOffset? HandedOverAt { get; private set; }
    public DateTimeOffset? CancelledAt { get; private set; }
    public string? CancelReason { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
    public Actor Actor { get; private set; } = null!;
    public string Fingerprint { get; private set; } = null!;
    public IReadOnlyCollection<OrderLine> Lines => _lines;

    /// <summary>
    /// What the customer asked for, by the ID of the line. A line never changes, but a note can say something personal, so it
    /// goes with the contact details (rule 10.7).
    /// </summary>
    public IReadOnlyDictionary<Guid, string>? LineNotes { get; private set; }

    private void Take(IEnumerable<OrderLine> lines)
    {
        _lines.AddRange(lines);
        var notes = _lines.Where(l => l.NewNote is not null).ToDictionary(l => l.Id, l => l.NewNote!);
        LineNotes = notes.Count > 0 ? notes : null;
    }

    public string? NoteOf(OrderLine line) => LineNotes?.GetValueOrDefault(line.Id);

    /// <summary>Set if guests of a table paid with it. A table can pay in several orders.</summary>
    public Guid? TabId { get; private set; }

    /// <summary>What the rules of the shop did to this order.</summary>
    public IReadOnlyCollection<OrderRule> Rules => _rules;

    /// <summary>Before the order is saved for the first time.</summary>
    public void Remember(IEnumerable<AppliedRule> rules) => Remember(rules.Select(RuleRecord.Of));

    /// <summary>The same for a sale without a connection, with what the till says.</summary>
    public void Remember(IEnumerable<RuleRecord> rules) => _rules.AddRange(rules.Select((rule, i) => OrderRule.Create(i + 1, rule)));

    /// <summary>
    /// A counter sale: the goods are handed over right away, and the caller records the payment in the same
    /// transaction (rule 5.2).
    /// </summary>
    public static Order SellAtCounter(
        Guid id, string number, Guid locationId, Currency currency, IEnumerable<OrderLine> lines, SaleTerms terms, string? discountReason,
        Guid? exchangeReturnId, Actor actor, string fingerprint, DateTimeOffset now)
    {
        var order = new Order
        {
            Id = id, Number = number, Channel = OrderChannel.Counter, LocationId = locationId,
            Status = OrderStatus.Completed, PaymentStatus = PaymentStatus.Unpaid, FulfillmentStatus = FulfillmentStatus.Fulfilled,
            Currency = currency.Code, PricesIncludeTax = terms.PricesIncludeTax, ReturnableUntil = terms.ReturnableUntil,
            DiscountReason = discountReason, ExchangeReturnId = exchangeReturnId, HandedOverAt = now, CreatedAt = now, Actor = actor, Fingerprint = fingerprint,
        };
        order.Take(lines);
        order.Total = order._lines.Sum(l => l.LineTotal);
        return order;
    }

    /// <summary>
    /// A customer orders in the web shop, or somebody of the shop writes the order down. The caller reserves the goods in
    /// the same transaction (rule 5.3).
    /// </summary>
    public static Order PlaceOnline(
        Guid id, string number, Guid locationId, Currency currency, IEnumerable<OrderLine> lines, OnlineTerms terms, Actor actor,
        string fingerprint, DateTimeOffset now)
    {
        var order = new Order
        {
            Id = id, Number = number, Channel = OrderChannel.Online, LocationId = locationId, Status = OrderStatus.Confirmed,
            PaymentStatus = PaymentStatus.Unpaid, FulfillmentStatus = FulfillmentStatus.Unfulfilled, Currency = currency.Code,
            PricesIncludeTax = terms.PricesIncludeTax, Delivery = terms.Delivery, PaymentChoice = terms.Payment, DeliveryFee = terms.DeliveryFee, Deposit = terms.Deposit,
            PayBefore = terms.PayBefore, ConfirmBefore = terms.ConfirmBefore, ReturnDays = terms.ReturnDays, ArriveFrom = terms.ArriveFrom, ArriveUntil = terms.ArriveUntil, CarrierId = terms.CarrierId, TrackingHash = terms.TrackingHash,
            Source = terms.Source, TellsCustomer = terms.TellsCustomer, SealedToken = terms.SealedToken, DiscountReason = terms.DiscountReason, CreatedAt = now, Actor = actor, Fingerprint = fingerprint,
        };
        order.Take(lines);
        order.Total = order._lines.Sum(l => l.LineTotal) + terms.DeliveryFee;
        order.Tell(OrderNews.Placed);
        return order;
    }

    /// <summary>Only while the shop still has the goods (rule 5.5). The caller releases them.</summary>
    public Result Cancel(string reason, DateTimeOffset now)
    {
        if (Status != OrderStatus.Confirmed)
        {
            return OnlineOrderErrors.Closed;
        }

        if (FulfillmentStatus != FulfillmentStatus.Unfulfilled)
        {
            return OnlineOrderErrors.HandedOver;
        }

        if (IsBooked)
        {
            return OnlineOrderErrors.IsBooked;
        }

        Close(reason, now);
        return Result.Success;
    }

    /// <summary>A carrier will come for the goods. The order does not end by itself any more.</summary>
    /// <param name="due">What the customer still has to pay.</param>
    public Result Book(decimal due)
    {
        var ready = CanLeave(due);
        if (ready.IsSuccess)
        {
            (IsBooked, ConfirmBefore) = (true, null);
        }

        return ready;
    }

    /// <summary>The carrier does not come after all.</summary>
    public void Unbook() => IsBooked = false;

    /// <summary>The goods leave with a carrier. The caller takes them out of stock.</summary>
    /// <param name="due">What the customer still has to pay.</param>
    /// <param name="asBooked">The carrier that was asked to come has them now.</param>
    public Result HandToCarrier(decimal due, bool asBooked = false)
    {
        if (asBooked)
        {
            Unbook();
        }

        var ready = CanLeave(due);
        if (ready.IsSuccess)
        {
            (FulfillmentStatus, IsOnTheWay, ConfirmBefore) = (FulfillmentStatus.Fulfilled, true, null);
            Tell(OrderNews.Sent);
        }

        return ready;
    }

    private Result CanLeave(decimal due)
    {
        if (Status != OrderStatus.Confirmed || FulfillmentStatus != FulfillmentStatus.Unfulfilled)
        {
            return OnlineOrderErrors.Closed;
        }

        if (due > Total - InAdvance)
        {
            return OnlineOrderErrors.NotPaid;
        }

        return IsBooked ? OnlineOrderErrors.IsBooked : Result.Success;
    }

    /// <summary>The customer takes the goods at the counter. The caller takes them out of stock and records the payment.</summary>
    /// <param name="endAfter">The end of the business day that is some days after a moment.</param>
    public Result HandToCustomer(DateTimeOffset now, Func<DateTimeOffset, int, DateTimeOffset> endAfter)
    {
        if (Status != OrderStatus.Confirmed || FulfillmentStatus != FulfillmentStatus.Unfulfilled)
        {
            return OnlineOrderErrors.Closed;
        }

        (FulfillmentStatus, ConfirmBefore) = (FulfillmentStatus.Fulfilled, null);
        ReachCustomer(now, endAfter);
        return Result.Success;
    }

    /// <summary>The carrier brought the goods to the customer.</summary>
    /// <param name="endAfter">The end of the business day that is some days after a moment.</param>
    public void Arrive(DateTimeOffset now, Func<DateTimeOffset, int, DateTimeOffset> endAfter)
    {
        IsOnTheWay = false;
        ReachCustomer(now, endAfter);
    }

    /// <summary>The goods of a failed delivery are back. The customer never had them, so the order is cancelled after all.</summary>
    public void CancelAfterFailedDelivery(string reason, DateTimeOffset now)
    {
        (FulfillmentStatus, IsOnTheWay, HandedOverAt) = (FulfillmentStatus.Unfulfilled, false, null);
        Close(reason, now);
    }

    /// <summary>A person in the shop looked at the order, for example called the customer, so it no longer ends by itself.</summary>
    public Result Keep()
    {
        if (Status != OrderStatus.Confirmed)
        {
            return OnlineOrderErrors.Closed;
        }

        ConfirmBefore = null;
        return Result.Success;
    }

    /// <summary>The customer chose to pay in advance, and not all of the money is there. Until then, nobody prepares the goods.</summary>
    public bool IsWaitingForMoney =>
        Status == OrderStatus.Confirmed && FulfillmentStatus == FulfillmentStatus.Unfulfilled && Total > 0
        && (Deposit > 0 ? !IsDepositPaid : PaymentChoice is not (null or Domain.Online.PaymentChoice.OnReceipt) && PaymentStatus is PaymentStatus.Unpaid or PaymentStatus.PartiallyPaid);

    /// <summary>The customer waits for the goods, and nothing else holds them up.</summary>
    public bool IsExpected => Status == OrderStatus.Confirmed && !IsWaitingForMoney && (FulfillmentStatus == FulfillmentStatus.Unfulfilled || IsOnTheWay);

    /// <summary>What the customer can expect now.</summary>
    public void Expect(DateOnly from, DateOnly until) => (ArriveFrom, ArriveUntil) = (from, until);

    /// <summary>The goods are not in the shop yet, and nobody can say it more exactly than this day.</summary>
    public void WaitFor(DateOnly day) => WaitsFor = day;

    /// <summary>The goods came, and they leave now. For everything that the customer had to wait for, the sale is today, and so is its cost.</summary>
    /// <param name="costOf">What one piece of a variant costs now, or null for what never is in the stock.</param>
    public void KnowCosts(Func<Guid, decimal?> costOf)
    {
        foreach (var line in _lines)
        {
            if (WaitsFor is not null && line.UnitId is null && costOf(line.VariantId) is { } cost)
            {
                line.KnowCost(cost);
            }
        }
    }

    /// <summary>Adds a second link, for someone who knows the number and the phone number. The first link stays valid.</summary>
    public void AllowFinding(string hash) => FoundTrackingHash = hash;

    public void BelongTo(Guid? accountId) => AccountId = accountId;

    /// <summary>The oldest link ends when there are too many.</summary>
    public void OpenFromAccount(string hash)
    {
        if (!AccountTrackingHashes.Contains(hash))
        {
            AccountTrackingHashes = [.. AccountTrackingHashes.TakeLast(MostDevices - 1), hash];
        }
    }

    /// <summary>Free text may name the customer (rule 10.2).</summary>
    public void ForgetReasons() => (CancelReason, DiscountReason, LineNotes) = (null, null, null);

    /// <summary>The customer bought it at a marketplace and paid there (rule 5.27).</summary>
    public bool IsOfMarketplace => Source is OrderSource.Shopee or OrderSource.TikTokShop;

    /// <summary>The guests of a table pay with it, before it is saved (rule 5.22).</summary>
    public void Settles(Guid tabId) => TabId = tabId;

    /// <summary>A counter sale to somebody whom the shop knows, before it is saved.</summary>
    /// <param name="paidLater">The part of the total that the customer pays another time. Until then, the order is not completed.</param>
    public void SellTo(Guid customerId, decimal paidLater)
    {
        CustomerId = customerId;
        if (paidLater > 0)
        {
            (Status, Due) = (OrderStatus.Confirmed, paidLater);
        }
    }

    /// <summary>The lines contain the discount already, as a part of the discount on the whole order.</summary>
    public void PayWithPoints(long points, decimal worth) => (PointsSpent, PointsDiscount) = (points, worth);

    /// <summary>Money and goods decide what the shop and the customer owe each other. Goods that come back pay for themselves first.</summary>
    public void UpdateOwed(decimal paid, decimal refunded, decimal returned)
    {
        Owed = Owes(paid, refunded, returned);
        if (Channel != OrderChannel.Counter || CustomerId is null)
        {
            return;
        }

        Due = Math.Max(0, Total - returned - (paid - refunded));
        if (Status == OrderStatus.Confirmed && Due == 0)
        {
            Status = OrderStatus.Completed;
        }
    }

    /// <summary>
    /// What the shop owes the customer: everything that was paid, minus what was paid back and what the customer keeps.
    /// </summary>
    /// <param name="returned">The value of the goods that came back.</param>
    public decimal Owes(decimal paid, decimal refunded, decimal returned) =>
        Math.Max(0, paid - refunded - (Status == OrderStatus.Cancelled ? 0 : Total - returned));

    private void Close(string reason, DateTimeOffset now)
    {
        (Status, CancelReason, CancelledAt, PayBefore, ConfirmBefore) = (OrderStatus.Cancelled, reason, now, null, null);
        Tell(OrderNews.Cancelled);
    }

    /// <summary>What happened since the order was loaded. The caller saves a message for each of them.</summary>
    public IReadOnlyList<OrderNews> TakeNews()
    {
        OrderNews[] news = [.. _news];
        _news.Clear();
        return news;
    }

    /// <param name="paidBack">All money that went back until now.</param>
    public void TellPaidBack(decimal paidBack)
    {
        if (paidBack > PaidBack)
        {
            PaidBack = paidBack;
            Tell(OrderNews.Refunded);
        }
    }

    /// <summary>Remembers news for the customer, if there is an address to send them to.</summary>
    public void Tell(OrderNews news)
    {
        if (TellsCustomer && !_news.Contains(news))
        {
            _news.Add(news);
        }
    }

    private void ReachCustomer(DateTimeOffset now, Func<DateTimeOffset, int, DateTimeOffset> endAfter) =>
        (HandedOverAt, ReturnableUntil) = (now, ReturnDays > 0 ? endAfter(now, ReturnDays) : null);

    /// <summary>The payment status follows from the money received and given back. Nobody sets it by hand (rule 5.1).</summary>
    /// <remarks>An order that is paid and handed over is completed, and stays so (rule 5.2).</remarks>
    public void UpdatePaymentStatus(decimal paid, decimal refunded)
    {
        var (wasPaid, wasDepositPaid) = (PaymentStatus == PaymentStatus.Paid, IsDepositPaid);
        PaymentStatus =
            refunded > 0 ? (refunded >= paid ? PaymentStatus.Refunded : PaymentStatus.PartiallyRefunded)
            : paid >= Total ? PaymentStatus.Paid
            : paid > 0 ? PaymentStatus.PartiallyPaid
            : PaymentStatus.Unpaid;
        // Whoever pays when the goods arrive is standing next to them, and money for a cancelled order goes back.
        IsDepositPaid = Deposit > 0 && paid - refunded >= Deposit;
        if (((PaymentStatus == PaymentStatus.Paid && !wasPaid) || (IsDepositPaid && !wasDepositPaid)) && Total > 0 && Status == OrderStatus.Confirmed && FulfillmentStatus == FulfillmentStatus.Unfulfilled)
        {
            Tell(OrderNews.Paid);
        }

        if (paid > 0)
        {
            // Even too little money keeps the order. A person decides what happens.
            (PayBefore, ConfirmBefore) = (null, null);
        }

        if (Status == OrderStatus.Confirmed && FulfillmentStatus == FulfillmentStatus.Fulfilled && !IsOnTheWay && paid - refunded >= Total)
        {
            Status = OrderStatus.Completed;
        }
    }

    /// <summary>
    /// Takes goods back. Never more than was sold (rule 7.1). Goods return to the location that sold them, unless the customer brings them to another one.
    /// </summary>
    /// <param name="alreadyReturned">The quantity of each line that came back earlier. Lock the order before loading it.</param>
    /// <param name="allowLate">The shop makes an exception for goods that come back too late.</param>
    public Result<Return> TakeBack(
        Guid returnId, IReadOnlyList<ReturnedItem> items, IReadOnlyDictionary<Guid, decimal> alreadyReturned, bool allowLate,
        Currency currency, Actor actor, string fingerprint, DateTimeOffset now, Guid? locationId = null)
    {
        if (FulfillmentStatus != FulfillmentStatus.Fulfilled)
        {
            return OnlineOrderErrors.NotHandedOver;
        }

        if (IsOnTheWay)
        {
            return OnlineOrderErrors.OnTheWay;
        }

        if (!allowLate && now > ReturnableUntil)
        {
            return OrderErrors.TooLate(ReturnableUntil.Value);
        }

        var returned = new Dictionary<Guid, decimal>(alreadyReturned);
        var lines = new List<ReturnLine>();
        foreach (var item in items)
        {
            if (_lines.SingleOrDefault(l => l.Id == item.OrderLineId) is not { } line)
            {
                return OrderErrors.LineNotFound;
            }

            if (line.Unit == UnitOfMeasure.Piece && !Quantity.IsWhole(item.Quantity))
            {
                return OrderErrors.OnlyWholePieces(line.ProductName);
            }

            var before = returned.GetValueOrDefault(line.Id);
            var after = before + item.Quantity;
            if (after > line.Quantity)
            {
                return before == line.Quantity
                    ? OrderErrors.AlreadyReturned(line.ProductName)
                    : OrderErrors.ReturnTooLarge(line.ProductName, line.Quantity - before);
            }

            returned[line.Id] = after;
            lines.Add(ReturnLine.Create(line, item, before, currency));
        }

        return Return.Create(returnId, Id, locationId ?? LocationId, lines, actor, fingerprint, now);
    }
}
