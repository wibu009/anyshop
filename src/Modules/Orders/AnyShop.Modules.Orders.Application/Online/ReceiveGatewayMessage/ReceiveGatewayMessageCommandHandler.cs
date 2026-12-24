using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Payments.Contracts;

namespace AnyShop.Modules.Orders.Application.Online.ReceiveGatewayMessage;

internal sealed class ReceiveGatewayMessageCommandHandler(IGatewayPayments gateway, OnlinePayments payments)
    : ICommandHandler<ReceiveGatewayMessageCommand, IReadOnlyDictionary<string, string>?>
{
    public async Task<Result<IReadOnlyDictionary<string, string>?>> HandleAsync(ReceiveGatewayMessageCommand command, CancellationToken ct)
    {
        var news = await gateway.ReadAsync(command.Gateway, command.Message, ct);
        var outcome = news switch
        {
            null => GatewayMessageOutcome.NotSigned,
            { PaymentId: var id } when id == Guid.Empty => GatewayMessageOutcome.NotFound,
            { Kind: GatewayNewsKind.Nothing } => GatewayMessageOutcome.TryAgain,
            // A repeated message counts once (docs/SECURITY.md).
            _ => await payments.RecordAsync(news, ct) || news.Kind != GatewayNewsKind.Paid ? GatewayMessageOutcome.Recorded : GatewayMessageOutcome.AlreadyKnown,
        };
        return Result.From(gateway.ReplyTo(command.Gateway, outcome));
    }
}
