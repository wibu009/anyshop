using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Accounting.Contracts;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Orders.Domain.Returns;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Infrastructure.Orders;

/// <summary>Tells the invoices what customers got and brought back, whichever use case did it.</summary>
internal sealed class SaleNews(IInvoices invoices) : ISaveStep
{
    public void Prepare(AnyShopDbContext db)
    {
        foreach (var order in db.ChangeTracker.Entries<Order>().ToList())
        {
            var handedOver = order.Property(o => o.HandedOverAt);
            if (handedOver.CurrentValue is not null && (order.State == EntityState.Added || (handedOver.IsModified && handedOver.OriginalValue is null)))
            {
                invoices.Sold(order.Entity.Id);
            }
        }

        foreach (var back in db.ChangeTracker.Entries<Return>().Where(r => r.State == EntityState.Added).ToList())
        {
            invoices.CameBack(back.Entity.Id);
        }
    }
}
