using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Orders.Domain.Accounts;
using AnyShop.Modules.Orders.Domain.Customers;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Configuration.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Accounts;

/// <summary>What the own account knows. Empty if nobody is signed in.</summary>
[Public]
public sealed record GetShopAccountQuery : IQuery<ShopAccountState>;

/// <param name="Account">Null if nobody is signed in.</param>
public sealed record ShopAccountState(ShopAccountResponse? Account);

/// <param name="Customer">What the counter knows, if somebody of the shop has connected both.</param>
public sealed record ShopAccountResponse(
    string Email, string? Name, string? Phone, IReadOnlyList<ShopAddress> Addresses, IReadOnlyList<Guid> Wishes, IReadOnlyList<AccountOrder> Orders, AccountCustomer? Customer);

/// <param name="IsOnline">Then it has a page. A sale at the counter has only what is here.</param>
/// <param name="Goods">The names of the products.</param>
public sealed record AccountOrder(string Number, bool IsOnline, string Status, string Currency, decimal Total, DateTimeOffset CreatedAt, IReadOnlyList<string> Goods);

/// <param name="Group">Whose prices they pay.</param>
/// <param name="PointWorth">What one point is worth at the counter. 0 if the shop has no points.</param>
/// <param name="Due">What they still have to pay.</param>
public sealed record AccountCustomer(string? Group, long Points, decimal PointWorth, decimal Due);

internal sealed class GetShopAccountQueryHandler(AccountDesk desk, IReadDb db, ISettings settings) : IQueryHandler<GetShopAccountQuery, ShopAccountState>
{
    private const int MostOrders = 100;

    public async Task<Result<ShopAccountState>> HandleAsync(GetShopAccountQuery query, CancellationToken ct)
    {
        if (await desk.FindIdAsync(ct) is not { } id || await db.Query<ShopAccount>().SingleOrDefaultAsync(a => a.Id == id, ct) is not { } account)
        {
            return new ShopAccountState(null);
        }

        var customerId = account.CustomerId;
        var orders = await db.Query<Order>().Where(o => o.AccountId == id || (customerId != null && o.CustomerId == customerId)).OrderByDescending(o => o.CreatedAt).Take(MostOrders)
            .Select(o => new { o.Number, IsOnline = o.AccountId == id && o.Channel == OrderChannel.Online, o.Status, o.Currency, o.Total, o.CreatedAt, Goods = o.Lines.OrderBy(l => l.Position).Select(l => l.ProductName).ToList() }).ToListAsync(ct);
        var customer = customerId is null ? null : await db.Query<Customer>().Where(c => c.Id == customerId).Select(c => new
        {
            Group = db.Query<CustomerGroup>().Where(g => g.Id == c.GroupId).Select(g => g.Name).SingleOrDefault(), Points = db.Query<PointMove>().Where(m => m.CustomerId == c.Id).Sum(m => m.Points),
            Due = db.Query<Order>().Where(o => o.CustomerId == c.Id).Sum(o => o.Due),
        }).SingleOrDefaultAsync(ct);
        return new ShopAccountState(new ShopAccountResponse(account.Email, account.Name, account.Phone, [.. account.Addresses],
            await db.Query<ShopWish>().Where(w => w.AccountId == id).OrderByDescending(w => w.CreatedAt).Select(w => w.ProductId).ToListAsync(ct),
            orders.ConvertAll(o => new AccountOrder(o.Number, o.IsOnline, o.Status.ToString(), o.Currency, o.Total, o.CreatedAt, [.. o.Goods.Distinct()])),
            customer is null ? null : new AccountCustomer(customer.Group, customer.Points, await settings.GetAsync(OrderSettings.PointWorth, ct), customer.Due)));
    }
}
