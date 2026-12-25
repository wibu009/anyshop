using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Orders.Application.Online.DecideRefund;

[Requires(Permission.ApproveRefunds)]
[PausedInEmergency]
public sealed record DecideRefundCommand(Guid Id, bool Approve) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"refund:{Id}";
}
