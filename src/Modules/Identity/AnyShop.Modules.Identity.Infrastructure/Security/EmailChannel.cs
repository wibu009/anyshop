using AnyShop.Modules.Identity.Application.Abstractions;
using AnyShop.Modules.Identity.Contracts;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace AnyShop.Modules.Identity.Infrastructure.Security;

internal sealed class EmailChannel(MailSettings settings) : IMessageChannel, IMail
{
    /// <summary>Connecting and sending each take at most this long.</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

    /// <summary>The server wants somebody to sign in first, so the settings are wrong and not the message.</summary>
    private const int SignInRequired = 530;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(settings.Host) && !string.IsNullOrWhiteSpace(settings.From);

    public async Task SendAsync(string recipient, string subject, string body, CancellationToken ct)
    {
        using var message = Write(settings.From!, MailboxAddress.Parse(recipient), subject, body);
        using var client = new SmtpClient();
        await InTimeAsync(token => ConnectAsync(client, token), ct);
        await InTimeAsync(token => client.SendAsync(message, token), ct);
        await LeaveAsync(client);
    }

    public async Task<MailOutcome> SendAsync(string recipient, string senderName, string subject, string body, CancellationToken ct)
    {
        // Without a name, because a name could carry the words of a stranger.
        if (!MailboxAddress.TryParse(recipient, out var mailbox) || mailbox.Address != recipient)
        {
            return MailOutcome.Refused;
        }

        using var message = Write(senderName, mailbox, subject, body);
        using var client = new SmtpClient();
        try
        {
            await InTimeAsync(token => ConnectAsync(client, token), ct);
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            // Whatever goes wrong here, the server has not seen the message yet.
            return MailOutcome.Away;
        }

        try
        {
            await InTimeAsync(token => client.SendAsync(message, token), ct);
        }
        catch (ServiceNotAuthenticatedException)
        {
            return MailOutcome.Away;
        }
        catch (SmtpCommandException e)
        {
            // A clear answer of the server, so the message did not go out.
            return (int)e.StatusCode switch { SignInRequired => MailOutcome.Away, >= 500 => MailOutcome.Refused, _ => MailOutcome.NotNow };
        }
        catch (Exception)
        {
            return MailOutcome.Unknown;
        }

        await LeaveAsync(client);
        return MailOutcome.Sent;
    }

    private MimeMessage Write(string senderName, MailboxAddress recipient, string subject, string body)
    {
        var message = new MimeMessage { Subject = subject, Body = new TextPart("plain") { Text = body } };
        message.From.Add(new MailboxAddress(senderName, settings.From!));
        message.To.Add(recipient);
        return message;
    }

    private async Task ConnectAsync(SmtpClient client, CancellationToken ct)
    {
        await client.ConnectAsync(settings.Host!, settings.Port, !settings.UseTls ? SecureSocketOptions.None
            : settings.Port == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls, ct);
        if (!string.IsNullOrEmpty(settings.User))
        {
            await client.AuthenticateAsync(settings.User, settings.Password ?? "", ct);
        }
    }

    private static async Task InTimeAsync(Func<CancellationToken, Task> work, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(Timeout);
        try
        {
            await work(timeout.Token);
        }
        catch (OperationCanceledException e) when (!ct.IsCancellationRequested)
        {
            throw new TimeoutException("The mail server did not answer.", e);
        }
    }

    /// <summary>The message is safe already, so a rude goodbye changes nothing.</summary>
    private static async Task LeaveAsync(SmtpClient client)
    {
        try
        {
            await InTimeAsync(token => client.DisconnectAsync(quit: true, token), CancellationToken.None);
        }
        catch (Exception e) when (e is IOException or TimeoutException or ProtocolException or CommandException)
        {
        }
    }
}
