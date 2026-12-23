namespace AnyShop.Common.Application.Access;

/// <summary>Proof that the person is there, and not only their open session.</summary>
public sealed record Confirmation(DateTimeOffset At, bool WithPasskey)
{
    /// <summary>Long enough for one change, too short for someone who finds an open computer later.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);
}
