using System.Net;
using System.Net.Mail;
using System.Net.Sockets;
using AnyShop.Modules.Identity.Application.Abstractions;
using AnyShop.Modules.Identity.Contracts;

namespace AnyShop.Modules.Identity.Infrastructure.Security;

internal sealed class EmailChannel(MailSettings settings) : IMessageChannel, IMail
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    public bool IsConfigured => !string.IsNullOrWhiteSpace(settings.Host) && !string.IsNullOrWhiteSpace(settings.From);

    public async Task SendAsync(string recipient, string subject, string body, CancellationToken ct)
    {
        using var message = new MailMessage(settings.From!, recipient, subject, body);
        await SendAsync(message, ct);
    }

    public async Task<MailOutcome> SendAsync(string recipient, string senderName, string subject, string body, CancellationToken ct)
    {
        try
        {
            using var message = new MailMessage(new MailAddress(settings.From!, senderName), new MailAddress(recipient)) { Subject = subject, Body = body };
            await SendAsync(message, ct);
            return MailOutcome.Sent;
        }
        catch (FormatException)
        {
            return MailOutcome.Refused;
        }
        catch (SmtpException e) when (e.InnerException is SocketException { SocketErrorCode: SocketError.ConnectionRefused or SocketError.HostNotFound or SocketError.TryAgain or SocketError.NoData or SocketError.HostUnreachable or SocketError.NetworkUnreachable })
        {
            return MailOutcome.NotNow;
        }
        catch (SmtpException e) when ((int)e.StatusCode is >= 400 and < 500)
        {
            return MailOutcome.NotNow;
        }
        catch (SmtpException e) when ((int)e.StatusCode is >= 500 and < 600)
        {
            return MailOutcome.Refused;
        }
        catch (Exception e) when (e is SmtpException or TimeoutException)
        {
            return MailOutcome.Unknown;
        }
    }

    private async Task SendAsync(MailMessage message, CancellationToken ct)
    {
        using var client = new SmtpClient(settings.Host, settings.Port) { EnableSsl = settings.UseTls };
        if (!string.IsNullOrEmpty(settings.User))
        {
            client.Credentials = new NetworkCredential(settings.User, settings.Password);
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(Timeout);
        try
        {
            await client.SendMailAsync(message, timeout.Token);
        }
        catch (OperationCanceledException e) when (!ct.IsCancellationRequested)
        {
            throw new TimeoutException("The mail server did not answer.", e);
        }
    }
}
