namespace AnyShop.Modules.Identity.Contracts;

public enum MailOutcome
{
    Sent,

    /// <summary>The mail server does not take this message, and never will.</summary>
    Refused,

    /// <summary>It certainly did not go out, and can go out later.</summary>
    NotNow,

    /// <summary>The connection broke at a moment when the server may have taken it already.</summary>
    Unknown,
}

/// <summary>Sends email with the mail server of the shop.</summary>
public interface IMail
{
    bool IsConfigured { get; }

    Task<MailOutcome> SendAsync(string recipient, string senderName, string subject, string body, CancellationToken ct);
}
