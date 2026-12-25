using AnyShop.Common.Application.Outbox;
using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Orders.Application.Online.Messages;
using AnyShop.Modules.Orders.Domain.Online;
using AnyShop.Modules.Orders.Domain.Orders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Modules.Orders.Infrastructure.Online;

/// <summary>Turns the news of the orders into messages, whichever use case made them.</summary>
internal sealed class CustomerNews(IOutbox outbox, TimeProvider clock) : ISaveStep
{
    public void Prepare(AnyShopDbContext db)
    {
        foreach (var order in db.ChangeTracker.Entries<Order>().Select(e => e.Entity).ToList())
        {
            var now = clock.GetUtcNow();
            foreach (var news in order.TakeNews())
            {
                // Never the same time twice, because the messages of an order go out one after another.
                now = now.AddMicroseconds(1);
                var message = CustomerMessage.Create(order.Id, news, now, news == OrderNews.Placed ? order.SealedToken : null);
                db.Add(message);
                outbox.Add(CustomerMail.Work, message.Id);
            }
        }
    }
}

internal sealed class CustomerMessageConfiguration : IEntityTypeConfiguration<CustomerMessage>
{
    public void Configure(EntityTypeBuilder<CustomerMessage> builder)
    {
        builder.ToTable("customer_messages");
        builder.Property(m => m.Id).ValueGeneratedNever();
        builder.Property(m => m.News).HasConversion<string>().HasMaxLength(20);
        builder.Property(m => m.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(m => m.SealedToken).HasMaxLength(500);
        builder.Property(m => m.Problem).HasMaxLength(300);
        builder.HasIndex(m => new { m.OrderId, m.CreatedAt });
        builder.HasOne<Order>().WithMany().HasForeignKey(m => m.OrderId).OnDelete(DeleteBehavior.Restrict);
    }
}
