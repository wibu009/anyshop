using AnyShop.Common.Application;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Accounting.Contracts;
using AnyShop.Modules.Orders.Domain.Customers;
using AnyShop.Modules.Orders.Domain.Orders;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Customers;

/// <summary>Decides whether somebody may take goods and pay another time.</summary>
internal sealed class CustomerDesk(ICustomerRepository customers, ICurrentAccess access)
{
    /// <summary>Locks the customer of a sale. Call it before the products are locked.</summary>
    /// <param name="paidLater">What the customer wants to pay another time.</param>
    public async Task<Result> CheckAsync(Guid customerId, decimal paidLater, CancellationToken ct)
    {
        if (await customers.LockAsync(customerId, ct) is not { } customer)
        {
            return CustomerErrors.Unknown;
        }

        if (paidLater == 0)
        {
            return Result.Success;
        }

        if (!access.Get().Has(Permission.SellOnCredit))
        {
            return CustomerErrors.CreditNotAllowed;
        }

        var left = customer.CreditLimit - await customers.GetDueAsync(customerId, ct);
        return paidLater <= left ? Result.Success : CustomerErrors.OverLimit(Math.Max(0, left));
    }
}

/// <summary>What all customers together still have to pay, for the page that shows the money of the shop.</summary>
internal sealed class CustomerDebts(IReadDb db) : IOpenDebts
{
    public async Task<OpenDebt> GetAsync(CancellationToken ct) => new("CustomersOwe", await db.Query<Order>().Where(o => o.Due > 0).SumAsync(o => o.Due, ct));
}
