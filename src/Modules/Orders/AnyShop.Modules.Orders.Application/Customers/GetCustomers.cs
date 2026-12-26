using AnyShop.Modules.Orders.Domain.Accounts;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Orders.Application.Online;
using AnyShop.Modules.Orders.Domain.Customers;
using AnyShop.Modules.Orders.Domain.Online;
using AnyShop.Modules.Orders.Domain.Orders;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Customers;

/// <summary>Finds the person who stands at the counter.</summary>
/// <param name="Text">A part of the name or of the phone number.</param>
[Requires(Permission.Sell, Permission.ManageCustomers)]
public sealed record FindCustomersQuery(string? Text) : IQuery<IReadOnlyList<CustomerMatch>>;

/// <summary>The same about one person, for whoever takes the money.</summary>
[Requires(Permission.Sell, Permission.ManageCustomers)]
public sealed record GetCustomerMatchQuery(Guid Id) : IQuery<CustomerMatch>;

/// <param name="Phone">Only the last digits for people who may not see contact details. They are enough to compare.</param>
/// <param name="Due">What this person still has to pay for earlier sales.</param>
/// <param name="Points">What this person has. Below zero if goods came back whose points were spent.</param>
/// <param name="PointWorth">What one point takes off a sale. 0 if nobody can use them.</param>
/// <param name="Group">Whose prices they pay.</param>
/// <param name="CreditLeft">How much more this person may owe.</param>
public sealed record CustomerMatch(Guid Id, string Name, string Phone, decimal Due, decimal CreditLeft, long Points, decimal PointWorth, string? Group);

/// <summary>Who owes most comes first.</summary>
/// <param name="OnlyOwing">Only people who have something to pay.</param>
[Requires(Permission.ManageCustomers)]
public sealed record GetCustomersQuery(string? Text, bool OnlyOwing) : IQuery<CustomersResponse>;

/// <param name="Due">What all customers together have to pay.</param>
/// <param name="HasMore">There are more than the list shows. Search for a name then.</param>
public sealed record CustomersResponse(decimal Due, bool HasMore, IReadOnlyList<CustomerResponse> Customers);

public sealed record CustomerResponse(Guid Id, string Name, string Phone, string? Note, decimal CreditLimit, decimal Due, DateTimeOffset? OldestUnpaidAt, Guid? GroupId);

/// <summary>One person, with everything they bought at the counter and in the web shop.</summary>
[Requires(Permission.ManageCustomers)]
public sealed record GetCustomerQuery(Guid Id) : IQuery<CustomerHistory>;

/// <param name="IsMasked">The phone number is not complete, so nobody saves it like that.</param>
/// <param name="AccountEmail">Of the account in the web shop that somebody has connected.</param>
/// <param name="Orders">The newest first, only of locations where the current account works.</param>
/// <param name="Payments">For goods that this person took earlier.</param>
public sealed record CustomerHistory(CustomerResponse Customer, bool IsMasked, bool IsRemoved, int OrderCount, IReadOnlyList<CustomerOrder> Orders, IReadOnlyList<CustomerPaymentResponse> Payments, bool UsesPoints, long Points, IReadOnlyList<PointMoveResponse> PointMoves, string? AccountEmail);

/// <param name="Reason">Only for a correction.</param>
public sealed record PointMoveResponse(Guid Id, string Kind, long Points, Guid? OrderId, string? Reason, DateTimeOffset CreatedAt, ActorResponse Actor);

public sealed record CustomerOrder(Guid Id, string Number, string Channel, string? Source, string Status, string Currency, decimal Total, decimal Due, DateTimeOffset CreatedAt);

public sealed record CustomerPaymentResponse(Guid Id, decimal Amount, DateTimeOffset CreatedAt, ActorResponse Actor);

internal static class CustomerSearch
{
    public static async Task<List<CustomerMatch>> LoadMatchesAsync(this IQueryable<Customer> customers, IReadDb db, ISettings settings, ICurrentAccess access, CancellationToken ct)
    {
        var seesContacts = access.Get().Has(Permission.ViewContacts);
        var found = await customers.Select(c => new { c.Id, c.Name, c.Phone, c.CreditLimit, Due = db.Query<Order>().Where(o => o.CustomerId == c.Id).Sum(o => o.Due),
            Group = db.Query<CustomerGroup>().Where(g => g.Id == c.GroupId).Select(g => g.Name).SingleOrDefault(),
            Points = db.Query<PointMove>().Where(m => m.CustomerId == c.Id).Sum(m => m.Points) }).ToListAsync(ct);
        var worth = await settings.GetAsync(OrderSettings.PointWorth, ct);
        return found.ConvertAll(c => new CustomerMatch(c.Id, c.Name, seesContacts ? c.Phone : Mask.Phone(c.Phone), c.Due, Math.Max(0, c.CreditLimit - c.Due), c.Points, worth, c.Group));
    }

    /// <summary>By a part of the name or of the number, however people write it.</summary>
    /// <param name="seesContacts">
    /// Everybody else only finds a complete number or its last three digits, which they see anyway. With any part, they could
    /// work out the hidden digits one by one.
    /// </param>
    public static IQueryable<Customer> Match(this IQueryable<Customer> customers, string text, bool seesContacts)
    {
        var (name, digits) = (text.ToLowerInvariant(), string.Concat(text.Where(char.IsAsciiDigit)));
        if (digits.Length < 3)
        {
            return customers.Where(c => c.Name.ToLower().Contains(name));
        }

        var key = OrderContact.KeyOf(digits);
        if (!seesContacts)
        {
            var isEnd = digits.Length == 3;
            return customers.Where(c => c.PhoneKey == key || (isEnd && c.PhoneKey.EndsWith(digits)) || c.Name.ToLower().Contains(name));
        }

        // The beginning of the same number: 0912 of somebody saved as +84 912, and the other way round. A country has 1 to 3 digits.
        var isInternational = text.StartsWith('+') || digits.StartsWith("00", StringComparison.Ordinal);
        var local = digits.TrimStart('0');
        List<string> beginnings = [.. (isInternational ? Enumerable.Range(1, 3).Where(n => local.Length >= n + 3).Select(n => local[n..]) : [local]).Where(b => b.Length >= 2)];
        return customers.Where(c => c.PhoneKey == key || beginnings.Any(b => c.PhoneKey.StartsWith(b)) || c.Name.ToLower().Contains(name)
            || c.Phone.Replace(" ", "").Replace("-", "").Replace(".", "").Replace("(", "").Replace(")", "").Contains(digits));
    }
}

internal sealed class FindCustomersQueryHandler(IReadDb db, ISettings settings, ICurrentAccess access) : IQueryHandler<FindCustomersQuery, IReadOnlyList<CustomerMatch>>
{
    private const int Most = 8;

    public async Task<Result<IReadOnlyList<CustomerMatch>>> HandleAsync(FindCustomersQuery query, CancellationToken ct)
    {
        var text = query.Text?.Trim() ?? "";
        // A letter would list strangers without helping anybody.
        if (text.Length is < 2 or > 100 || text.Contains('\0'))
        {
            return Result.From<IReadOnlyList<CustomerMatch>>([]);
        }

        return await db.Query<Customer>().Where(c => c.RemovedAt == null).Match(text, access.Get().Has(Permission.ViewContacts)).OrderBy(c => c.Name).ThenBy(c => c.Id).Take(Most).LoadMatchesAsync(db, settings, access, ct);
    }
}

internal sealed class GetCustomerMatchQueryHandler(IReadDb db, ISettings settings, ICurrentAccess access) : IQueryHandler<GetCustomerMatchQuery, CustomerMatch>
{
    public async Task<Result<CustomerMatch>> HandleAsync(GetCustomerMatchQuery query, CancellationToken ct) =>
        await db.Query<Customer>().Where(c => c.Id == query.Id && c.RemovedAt == null).LoadMatchesAsync(db, settings, access, ct) is [var customer] ? customer : CustomerErrors.NotFound;
}

internal sealed class GetCustomersQueryHandler(IReadDb db, ICurrentAccess access) : IQueryHandler<GetCustomersQuery, CustomersResponse>
{
    private const int Most = 200;

    public async Task<Result<CustomersResponse>> HandleAsync(GetCustomersQuery query, CancellationToken ct)
    {
        var seesContacts = access.Get().Has(Permission.ViewContacts);
        var customers = db.Query<Customer>().Where(c => c.RemovedAt == null);
        if (query.Text?.Trim() is { Length: > 0 and <= 100 } text && !text.Contains('\0'))
        {
            customers = customers.Match(text, seesContacts);
        }

        var all = customers.Select(c => new
        {
            Customer = c, Due = db.Query<Order>().Where(o => o.CustomerId == c.Id).Sum(o => o.Due),
            OldestUnpaidAt = db.Query<Order>().Where(o => o.CustomerId == c.Id && o.Due > 0).Min(o => (DateTimeOffset?)o.CreatedAt),
        });
        var found = await (query.OnlyOwing ? all.Where(x => x.Due > 0) : all).OrderByDescending(x => x.Due).ThenBy(x => x.Customer.Name).ThenBy(x => x.Customer.Id).Take(Most + 1).ToListAsync(ct);
        return new CustomersResponse(await db.Query<Order>().Where(o => o.Due > 0).SumAsync(o => o.Due, ct), found.Count > Most, [.. found.Take(Most).Select(x => new CustomerResponse(
            x.Customer.Id, x.Customer.Name, seesContacts ? x.Customer.Phone : Mask.Phone(x.Customer.Phone), x.Customer.Note, x.Customer.CreditLimit, x.Due, x.OldestUnpaidAt, x.Customer.GroupId))]);
    }
}

internal sealed class GetCustomerQueryHandler(IReadDb db, ISettings settings, IActorNames actorNames, ICurrentAccess currentAccess) : IQueryHandler<GetCustomerQuery, CustomerHistory>
{
    private const int Most = 200;

    public async Task<Result<CustomerHistory>> HandleAsync(GetCustomerQuery query, CancellationToken ct)
    {
        if (await db.Query<Customer>().SingleOrDefaultAsync(c => c.Id == query.Id, ct) is not { } customer)
        {
            return CustomerErrors.NotFound;
        }

        var access = currentAccess.Get();
        var (locationIds, isRemoved) = (access.LocationIds, customer.RemovedAt is not null);
        var orders = db.Query<Order>().Where(o => locationIds == null || locationIds.Contains(o.LocationId))
            // Whoever orders in the web shop types a phone number that nobody checks. So this only shows what fits, and never makes a debt.
            .Where(o => o.CustomerId == customer.Id || (!isRemoved && db.Query<OrderContact>().Any(c => c.OrderId == o.Id && c.PhoneKey == customer.PhoneKey)));
        var page = await orders.OrderByDescending(o => o.CreatedAt).ThenByDescending(o => o.Id).Take(Most)
            .Select(o => new CustomerOrder(o.Id, o.Number, o.Channel.ToString(), o.Source == null ? null : o.Source.Value.ToString(), o.Status.ToString(), o.Currency, o.Total, o.Due, o.CreatedAt)).ToListAsync(ct);
        var payments = await db.Query<CustomerPayment>().Where(p => p.CustomerId == customer.Id).OrderByDescending(p => p.CreatedAt).Take(Most).ToListAsync(ct);
        var points = db.Query<PointMove>().Where(m => m.CustomerId == customer.Id);
        var moves = await points.OrderByDescending(m => m.CreatedAt).ThenByDescending(m => m.Id).Take(Most).ToListAsync(ct);
        var names = await actorNames.LoadAsync(payments.Select(p => p.Actor).Concat(moves.Select(m => m.Actor)), ct);
        var unpaid = db.Query<Order>().Where(o => o.CustomerId == customer.Id && o.Due > 0);
        var seesContacts = access.Has(Permission.ViewContacts);
        return new CustomerHistory(
            new CustomerResponse(customer.Id, customer.Name, seesContacts ? customer.Phone : Mask.Phone(customer.Phone), customer.Note, customer.CreditLimit,
                await unpaid.SumAsync(o => o.Due, ct), await unpaid.MinAsync(o => (DateTimeOffset?)o.CreatedAt, ct), customer.GroupId),
            !seesContacts, isRemoved, await orders.CountAsync(ct), page, payments.ConvertAll(p => new CustomerPaymentResponse(p.Id, p.Amount, p.CreatedAt, names[p.Actor])),
            await settings.GetAsync(OrderSettings.AmountForPoint, ct) > 0 || await settings.GetAsync(OrderSettings.PointWorth, ct) > 0, await points.SumAsync(m => m.Points, ct), moves.ConvertAll(m => new PointMoveResponse(m.Id, m.Kind.ToString(), m.Points, m.OrderId, m.Reason, m.CreatedAt, names[m.Actor])),
            await db.Query<ShopAccount>().Where(a => a.CustomerId == customer.Id).Select(a => seesContacts ? a.Email : "…").SingleOrDefaultAsync(ct));
    }
}
