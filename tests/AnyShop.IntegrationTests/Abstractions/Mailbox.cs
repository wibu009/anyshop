using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using AnyShop.Modules.Identity.Application.Abstractions;
using AnyShop.Modules.Identity.Contracts;

namespace AnyShop.IntegrationTests.Abstractions;

public sealed record Mail(string Recipient, string Subject, string Body)
{
    /// <summary>The secret in the link that cancels a change.</summary>
    public string? CancelToken => Regex.Match(Body, @"/#/cancel-change/(\S+)") is { Success: true } link ? link.Groups[1].Value : null;
}

/// <summary>Takes the place of the mail server.</summary>
public sealed class Mailbox : IMessageChannel, IMail
{
    /// <summary>What the mail server says about the next messages to customers.</summary>
    public MailOutcome Outcome { get; set; } = MailOutcome.Sent;

    /// <summary>A message is on its way until this is finished.</summary>
    public Task? Hold { get; set; }

    /// <summary>Every try to reach a customer, also those that failed.</summary>
    public int Tries;

    /// <summary>How many were on their way at the same time, at most.</summary>
    public int MostAtOnce;
    private int _now;

    /// <summary>To the owner.</summary>
    public ConcurrentQueue<Mail> Mails { get; } = [];
    public ConcurrentQueue<Mail> ToCustomers { get; } = [];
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

    public async Task<MailOutcome> SendAsync(string recipient, string senderName, string subject, string body, CancellationToken ct)
    {
        Interlocked.Increment(ref Tries);
        MostAtOnce = Math.Max(MostAtOnce, Interlocked.Increment(ref _now));
        await (Hold ?? Task.CompletedTask);
        Interlocked.Decrement(ref _now);
        if (Outcome == MailOutcome.Sent)
        {
            ToCustomers.Enqueue(new Mail(recipient, subject, body));
        }

        return Outcome;
    }
}
