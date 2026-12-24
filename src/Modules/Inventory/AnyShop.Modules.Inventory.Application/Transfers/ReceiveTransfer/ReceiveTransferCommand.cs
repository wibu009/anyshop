using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Inventory.Application.Transfers.ReceiveTransfer;

public sealed record ArrivedLine(Guid LineId, decimal? Quantity);

/// <summary>Says what arrived. Whatever is missing got lost on the way. Safe to repeat.</summary>
/// <param name="Arrived">Lines that are not in it arrived completely.</param>
/// <param name="CameBack">The goods are back at the location that sent them.</param>
[Requires(Permission.MoveStock)]
public sealed record ReceiveTransferCommand(Guid Id, List<ArrivedLine>? Arrived, bool CameBack = false) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"transfer:{Id}";
}
