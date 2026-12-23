using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using AnyShop.Modules.Identity.Application.Abstractions;

namespace AnyShop.IntegrationTests.Abstractions;

public sealed record Mail(string Recipient, string Subject, string Body)
{
    /// <summary>The secret in the link that cancels a change.</summary>
    public string? CancelToken => Regex.Match(Body, @"/#/cancel-change/(\S+)") is { Success: true } link ? link.Groups[1].Value : null;
}

/// <summary>Takes the place of the mail server.</summary>
public sealed class Mailbox : IMessageChannel
{
    public ConcurrentQueue<Mail> Mails { get; } = [];
    public bool IsConfigured { get; set; } = true;
    public bool IsBroken { get; set; }

    public Task SendAsync(string recipient, string subject, string body, CancellationToken ct)
    {
        if (IsBroken)
        {
            throw new InvalidOperationException("The mail server is away.");
        }

        Mails.Enqueue(new Mail(recipient, subject, body));
        return Task.CompletedTask;
    }
}
