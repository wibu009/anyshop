using System.Collections.ObjectModel;

namespace AnyShop.Modules.Orders.Domain.Returns;

public interface IReturnRepository
{
    Task<Return?> FindAsync(Guid id, CancellationToken ct);

    /// <summary>How much of each line of the order came back so far.</summary>
    Task<IReadOnlyDictionary<Guid, decimal>> GetReturnedQuantitiesAsync(Guid orderId, CancellationToken ct);

    void Add(Return goodsReturn);
}
