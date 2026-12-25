using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Outbox;
using AnyShop.Common.Application.Secrets;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Orders.Domain.Online;
using AnyShop.Modules.Orders.Domain.Orders;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Online.Messages;

/// <summary>
/// Sends the messages to customers, after the change that they are about. A message that may have gone out already is
/// never sent again: somebody who gets no message looks at the order, but two messages make people doubt.
/// </summary>
internal sealed class CustomerMessenger(
    IReadDb db, IOnlineOrderRepository online, IUnitOfWork unitOfWork, IMail mail, ISecretBox secrets, ISettings settings, WebLinks links, MailLane lane, TimeProvider clock) : IOutboxHandler
{
    public const string Purpose = "tracking-link";


    /// <summary>Old news only confuse.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromDays(1);

    /// <summary>Anybody can type the address of somebody else.</summary>
    private const int MostPerAddressAndDay = 20;

    public string Kind => CustomerMail.Work;

    public async Task<TimeSpan?> HandleAsync(Guid subjectId, int attempt, CancellationToken ct)
    {
        if (lane.TryEnter() is { } wait)
        {
            return wait;
        }

        var isAway = false;
        try
        {
            (var next, isAway) = await SendAsync(subjectId, attempt, ct);
            return next;
        }
        finally
        {
            lane.Leave(isAway);
        }
    }

    private async Task<(TimeSpan? Next, bool IsAway)> SendAsync(Guid subjectId, int attempt, CancellationToken ct)
    {
        Letter? letter = null;
        var hasOlder = false;
        await ChangeAsync(subjectId, async message =>
        {
            // First "thank you", and then "cancelled".
            hasOlder = await db.Query<CustomerMessage>().AnyAsync(m => m.OrderId == message.OrderId && m.CreatedAt < message.CreatedAt
                && (m.Status == CustomerMessageStatus.Waiting || m.Status == CustomerMessageStatus.Sending), ct);
            if (hasOlder)
            {
                return;
            }

            if (message.Status == CustomerMessageStatus.Sending)
            {
                message.Close(CustomerMessageStatus.Failed, "Nobody knows whether this message went out, so it was not sent again.", clock.GetUtcNow());
            }
            else if (message.Status == CustomerMessageStatus.Waiting)
            {
                (letter, var problem) = await WriteAsync(message, ct);
                if (letter is null)
                {
                    message.Close(CustomerMessageStatus.Skipped, problem, clock.GetUtcNow());
                }
                else
                {
                    message.TrySend();
                }
            }
        }, ct);
        if (letter is null)
        {
            // Usually the older one is being sent right now. If the mail server is away, it can take longer.
            return (hasOlder ? TimeSpan.FromSeconds(Math.Min(60, 3 * attempt)) : null, false);
        }

        // The question to the mail server is outside the transaction, and nobody hangs up in the middle of the answer.
        var outcome = await mail.SendAsync(letter.Recipient, letter.Shop, letter.Subject, letter.Body, CancellationToken.None);
        TimeSpan? next = null;
        await ChangeAsync(subjectId, message =>
        {
            var now = clock.GetUtcNow();
            switch (outcome)
            {
                case MailOutcome.Sent:
                    message.Close(CustomerMessageStatus.Sent, null, now);
                    break;
                case MailOutcome.NotNow or MailOutcome.Away when now < message.CreatedAt + Patience:
                    message.WaitAgain("The mail server does not answer. It is tried again.");
                    next = TimeSpan.FromMinutes(Math.Min(60, Math.Pow(2, Math.Min(message.Tries, 6))));
                    break;
                case MailOutcome.Unknown:
                    message.Close(CustomerMessageStatus.Failed, "Nobody knows whether this message went out, so it was not sent again.", now);
                    break;
                default:
                    message.Close(CustomerMessageStatus.Failed, "The mail server did not take this message.", now);
                    break;
            }

            return Task.CompletedTask;
        }, CancellationToken.None);
        return (next, outcome is MailOutcome.Away or MailOutcome.Unknown);
    }

    private Task ChangeAsync(Guid id, Func<CustomerMessage, Task> change, CancellationToken ct) => unitOfWork.InTransactionAsync<bool>($"message:{id}", async () =>
    {
        if (await online.FindMessageAsync(id, ct) is { } message)
        {
            await change(message);
        }

        return true;
    }, ct);

    private async Task<(Letter? Letter, string? Problem)> WriteAsync(CustomerMessage message, CancellationToken ct)
    {
        if (!mail.IsConfigured)
        {
            return (null, "The server has no mail server.");
        }

        if (!await settings.GetAsync(CustomerMail.Kinds[message.News], ct))
        {
            return (null, "The shop does not send this message.");
        }

        var now = clock.GetUtcNow();
        var contact = await db.Query<OrderContact>().SingleAsync(c => c.OrderId == message.OrderId, ct);
        if (contact.Email is not { } address || now > message.CreatedAt + Patience)
        {
            return (null, contact.Email is null ? "The customer has no email address any more." : "The news were too old.");
        }

        var (today, key) = (now.AddDays(-1), address.ToLowerInvariant());
        // Several messages go out at the same time, so each waits until the one before is counted.
        await unitOfWork.LockAsync($"mail-address:{key}", ct);
        var recent = await db.Query<CustomerMessage>().CountAsync(m => (m.Status == CustomerMessageStatus.Sending || (m.Status == CustomerMessageStatus.Sent && m.ClosedAt > today))
            && db.Query<OrderContact>().Any(c => c.OrderId == m.OrderId && c.Email!.ToLower() == key), ct);
        if (recent >= MostPerAddressAndDay)
        {
            return (null, "This address got very many messages today.");
        }

        var order = await db.Query<Order>().Include(o => o.Lines).SingleAsync(o => o.Id == message.OrderId, ct);
        var isVietnamese = await settings.GetAsync(CustomerMail.Language, ct) == "Vietnamese";
        var currency = Currency.FromCode(order.Currency);
        var name = await settings.GetAsync(ShopFormat.Name, ct);
        var shop = string.IsNullOrWhiteSpace(name) ? links.WebUrl.Host : name;
        string Say(string text, params (string, string)[] values) => MailText.Say(isVietnamese, text, values);
        string Money(decimal amount) => MailText.Money(isVietnamese, amount, currency);

        var (subject, body) = MailText.English[message.News];
        var parts = new List<string> { Say(body, ("number", order.Number), ("refunded", Money(order.PaidBack))) };
        if (message.News == OrderNews.Placed)
        {
            parts.Add(string.Join('\n', order.Lines.GroupBy(l => (l.ProductName, l.Options)).Select(g =>
                $"{DecimalText.Format(g.Sum(l => l.Quantity))} × {g.Key.ProductName}{(g.Key.Options.Length > 0 ? $" ({g.Key.Options})" : "")}  {Money(g.Sum(l => l.LineTotal))}")));
            parts.Add(Say(MailText.Total, ("total", Money(order.Total))));
        }

        if (message.News == OrderNews.Sent && await db.Query<Shipment>().Where(s => s.OrderId == order.Id).OrderByDescending(s => s.SentAt).FirstOrDefaultAsync(ct) is { TrackingCode: { } code } shipment)
        {
            parts.Add(Say(MailText.Carrier, ("carrier", shipment.Carrier), ("code", code)));
        }

        parts.Add(message.SealedToken is { } box && secrets.Open(Purpose, box) is { } token
            ? Say(MailText.OwnLink, ("link", links.Order(token).ToString())) : Say(MailText.FindLink, ("link", links.Track.ToString())));
        parts.Add(Say(MailText.Reason, ("shop", shop)));
        return (new Letter(address, shop, Say(subject, ("number", order.Number)), string.Join("\n\n", parts)), null);
    }

    private sealed record Letter(string Recipient, string Shop, string Subject, string Body);
}
