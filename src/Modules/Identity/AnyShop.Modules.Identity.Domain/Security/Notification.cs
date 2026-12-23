namespace AnyShop.Modules.Identity.Domain.Security;

/// <summary>
/// A message to the owner through a channel outside the shop. It is saved together with what it is about, and a
/// worker sends it afterwards and tries again if that fails.
/// </summary>
public sealed class Notification
{
    private const int MaxAttempts = 12;

    private Notification()
    {
    }

    public Guid Id { get; private set; }
    public string Recipient { get; private set; } = null!;
    public string Subject { get; private set; } = null!;
    public string Body { get; private set; } = null!;

    /// <summary>The message contains a link that cancels this change.</summary>
    public Guid? PendingChangeId { get; private set; }

    /// <summary>
    /// The hashes of the secrets in the links, one for each attempt: a message can arrive although the mail server
    /// reported a failure. A secret is made when the message is sent, so it is never stored.
    /// </summary>
    public IReadOnlyList<string> CancelTokenHashes { get; private set; } = [];
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? SentAt { get; private set; }
    public int Attempts { get; private set; }

    /// <summary>Empty when it was sent, or when there is no point in trying again.</summary>
    public DateTimeOffset? NextAttemptAt { get; private set; }

    public static Notification Create(string recipient, string subject, string body, Guid? pendingChangeId, DateTimeOffset now) =>
        new()
        {
            Id = Guid.CreateVersion7(), Recipient = recipient, Subject = subject, Body = body, PendingChangeId = pendingChangeId,
            CreatedAt = now, NextAttemptAt = now,
        };

    /// <summary>
    /// Counts the attempt before it is made. If the application stops in between, the message is sent again later,
    /// because twice is better than never.
    /// </summary>
    public void StartAttempt(string? cancelTokenHash, DateTimeOffset now)
    {
        Attempts++;
        CancelTokenHashes = cancelTokenHash is null ? CancelTokenHashes : [.. CancelTokenHashes, cancelTokenHash];
        NextAttemptAt = Attempts < MaxAttempts ? now + TimeSpan.FromMinutes(Math.Pow(2, Attempts - 1)) : null;
    }

    public void Finish(DateTimeOffset now) => (SentAt, NextAttemptAt) = (now, null);
}
