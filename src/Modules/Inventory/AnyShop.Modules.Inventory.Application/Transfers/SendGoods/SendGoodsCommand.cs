using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Inventory.Application.Transfers.SendGoods;

/// <param name="Serial">Only for products that are counted by serial number. Then the quantity can be left out.</param>
public sealed record TransferLine(Guid VariantId, decimal? Quantity, string? Serial = null);

/// <summary>Sends goods to another location (rule 3.7). Until somebody receives them there, nobody can sell them.</summary>
/// <param name="Id">Chosen by the client, so it can repeat the command safely (rule 5.9).</param>
[Requires(Permission.MoveStock)]
public sealed record SendGoodsCommand(Guid Id, Guid FromId, Guid ToId, string? Note, List<TransferLine>? Lines) : ICommand<SaveOutcome>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"transfer:{Id}";
}
