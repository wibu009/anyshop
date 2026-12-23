using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Domain.Security;
using AnyShop.Modules.Identity.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Identity.Application.Security.ChangeNotificationEmail;

internal sealed class ChangeNotificationEmailCommandHandler(SecurityMessages messages, SensitiveChanges changes)
    : ICommandHandler<ChangeNotificationEmailCommand, ChangeOutcome>
{
    public async Task<Result<ChangeOutcome>> HandleAsync(ChangeNotificationEmailCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        var email = checks.Text(command.Email, "email", "Email", 254);
        checks.That(User.IsEmail(email), "email", "This is not an email address.");
        if (checks.Error is { } error)
        {
            return error;
        }

        return email == await messages.GetAddressAsync(ct)
            ? ChangeOutcome.Applied
            : await changes.RequestAsync(ChangeKind.NotificationEmail, $"Send security messages to {email}", new NewNotificationEmail(email), ct);
    }
}
