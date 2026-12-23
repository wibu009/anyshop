namespace AnyShop.Modules.Identity.Application.Abstractions;

/// <summary>Reaches the owner outside the shop, for example by email.</summary>
public interface IMessageChannel
{
    /// <summary>False if the server has no settings for it. Then messages only show up inside the shop.</summary>
    bool IsConfigured { get; }

    /// <exception cref="Exception">The message could not be sent. It is tried again later.</exception>
    Task SendAsync(string recipient, string subject, string body, CancellationToken ct);
}
