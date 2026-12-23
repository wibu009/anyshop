using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Orders.Application.Online.FindTracking;

/// <summary>
/// For a customer who lost the link: the number and the phone number together open the order (rule 10.1). It gives a
/// new link, and the old one stops working.
/// </summary>
[Public]
public sealed record FindTrackingCommand(string? Number, string? Phone, string? TrackingToken) : ICommand<string>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"track:{Number}";
}
