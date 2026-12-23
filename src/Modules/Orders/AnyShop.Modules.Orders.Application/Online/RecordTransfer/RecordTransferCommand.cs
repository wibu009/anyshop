using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Orders.Application.Online.RecordTransfer;

/// <summary>A person saw the money on the bank account of the shop (rule 6.3).</summary>
/// <param name="Id">Chosen by the client, so one transfer is never recorded twice.</param>
[Requires(Permission.ConfirmPayments)]
public sealed record RecordTransferCommand(Guid Id, Guid OrderId, decimal? Amount, string? Reference) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"payment:{Id}";
}
