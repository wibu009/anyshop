using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Orders.Application.Online.RemoveContact;

/// <summary>Removes the personal details of a customer. The order itself stays (rule 10.2).</summary>
[Requires(Permission.ViewContacts)]
[Confirmed]
[PausedInEmergency]
public sealed record RemoveContactCommand(Guid OrderId) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"online:{OrderId}";
}
