using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Orders.Domain.Making;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Modules.Orders.Infrastructure.Making;

internal sealed class MadeTicketRepository(AnyShopDbContext db) : IMadeTicketRepository
{
    public Task<MadeTicket?> FindAsync(Guid id, CancellationToken ct) => db.Set<MadeTicket>().SingleOrDefaultAsync(t => t.Id == id, ct);

    public void Add(MadeTicket ticket) => db.Add(ticket);

    public void Remove(MadeTicket ticket) => db.Remove(ticket);
}

internal sealed class MadeTicketConfiguration : IEntityTypeConfiguration<MadeTicket>
{
    public void Configure(EntityTypeBuilder<MadeTicket> builder)
    {
        builder.ToTable("made_tickets");
        builder.Property(t => t.Id).ValueGeneratedNever();
        builder.HasActor(t => t.Actor);
    }
}
