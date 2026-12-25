namespace AnyShop.Modules.Orders.Domain.Making;

public interface IMadeTicketRepository
{
    Task<MadeTicket?> FindAsync(Guid id, CancellationToken ct);
    void Add(MadeTicket ticket);
    void Remove(MadeTicket ticket);
}
