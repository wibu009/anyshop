namespace AnyShop.Modules.Identity.Domain.Sessions;

/// <summary>One browser in which somebody is signed in. The cookie names it, so it can be ended from somewhere else.</summary>
public sealed class Session
{
    /// <summary>Without a click for this long, the browser forgets it.</summary>
    public static readonly TimeSpan Idle = TimeSpan.FromHours(12);

    /// <summary>Then the person signs in again, however often they click. So a stolen session does not live forever.</summary>
    public static readonly TimeSpan Longest = TimeSpan.FromDays(30);

    /// <summary>How long a device counts as known after the last sign-in on it.</summary>
    public static readonly TimeSpan Remembered = TimeSpan.FromDays(180);

    private Session()
    {
    }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }

    /// <summary>Recognizes a browser that signs in again. The browser has the secret, and here is only its hash.</summary>
    public string DeviceHash { get; private set; } = null!;

    /// <summary>For people, for example "Chrome on Windows". The browser says it, so it proves nothing.</summary>
    public string Device { get; private set; } = null!;
    public string? Address { get; private set; }

    /// <summary>The number of the account when this session was last renewed. An older one has ended.</summary>
    public int Version { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>Accurate to a few minutes.</summary>
    public DateTimeOffset LastUsedAt { get; private set; }
    public DateTimeOffset? EndedAt { get; private set; }

    public static Session Start(Guid userId, string deviceHash, string device, string? address, int version, DateTimeOffset now) =>
        new()
        {
            Id = Guid.CreateVersion7(), UserId = userId, DeviceHash = deviceHash, Device = device, Address = address, Version = version,
            CreatedAt = now, LastUsedAt = now,
        };

    /// <summary>All other sessions of the account end, and this one goes on. It does not become younger.</summary>
    public void Continue(int version) => Version = version;

    public void End(DateTimeOffset now) => EndedAt ??= now;
}
