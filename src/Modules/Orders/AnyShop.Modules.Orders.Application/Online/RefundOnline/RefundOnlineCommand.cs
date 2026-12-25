using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Orders.Application.Online.RefundOnline;

/// <summary>Sends money back the way it came (rule 6.6). It counts once the gateway confirms it (rule 6.7).</summary>
/// <param name="Id">Chosen by the client, so a repeated request never pays twice.</param>
[Requires(Permission.ApproveRefunds)]
[PausedInEmergency]
public sealed record RefundOnlineCommand(Guid Id, Guid PaymentId, decimal? Amount) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"refund:{Id}";
}

/// <summary>The gateway gave no clear answer, so a person looked into its portal.</summary>
[Requires(Permission.ApproveRefunds)]
[Confirmed]
[PausedInEmergency]
public sealed record DecideOnlineRefundCommand(Guid Id, bool IsPaidBack) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"refund:{Id}";
}
