using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Orders.Application.Online.CancelByCustomer;

[Public]
public sealed record CancelByCustomerCommand(string? Token) : ICommand<string>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"cancel:{Online.TrackingToken.Hash(Token ?? "")}";
}
