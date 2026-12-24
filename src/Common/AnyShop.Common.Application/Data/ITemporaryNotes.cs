namespace AnyShop.Common.Application.Data;

/// <summary>
/// What the shop has to remember for minutes, and what every server has to know: the next request can reach another one.
/// It is saved at once and apart from the transaction of the request, so a request that fails does not undo it.
/// </summary>
public interface ITemporaryNotes
{
    /// <param name="owner">Whose note it is. Everybody has their own limit, so nobody pushes out the notes of others.</param>
    /// <param name="most">About so many notes of the owner stay. The oldest ones go first.</param>
    Task<Guid> AddAsync(string kind, string owner, string? text, TimeSpan lifetime, int most, CancellationToken ct);

    /// <summary>Takes a note away, so it counts once. Nothing if it is unknown, used, too old, or belongs to somebody else.</summary>
    Task<TemporaryNote?> TakeAsync(Guid id, string kind, string owner, CancellationToken ct);

    /// <summary>The newest note of the owner. It stays.</summary>
    Task<TemporaryNote?> FindLatestAsync(string kind, string owner, CancellationToken ct);

    Task ClearAsync(string kind, string owner, CancellationToken ct);

    /// <summary>Deletes what is too old. Nobody can read it any more, but it must not wait in the database for the next note.</summary>
    Task ClearExpiredAsync(CancellationToken ct);

    /// <summary>Counts a try. False if the owner already had this many in the window.</summary>
    Task<bool> MayTryAsync(string kind, string owner, int most, TimeSpan window, CancellationToken ct);
}

public sealed record TemporaryNote(string? Text);
