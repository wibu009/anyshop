using System.Text.Json;
using AnyShop.Common.Application.Data;

namespace AnyShop.Modules.Orders.Application.Online;

/// <param name="Accuracy">In meters, as the phone says.</param>
public sealed record Position(double Latitude, double Longitude, double? Accuracy, DateTimeOffset At);

/// <summary>
/// Where somebody who delivers is right now. Only the last position is kept, only for a few minutes, and nothing of it after
/// the delivery. So nobody can find out later where a person was.
/// </summary>
internal sealed class Positions(ITemporaryNotes notes)
{
    private const string Kind = "delivery-position";
    private const string TripKind = "delivery-trip";

    /// <summary>A trip that nobody ends is over at the end of a working day.</summary>
    private static readonly TimeSpan LongestTrip = TimeSpan.FromHours(12);
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(3);

    /// <summary>Only between this and <see cref="ClearAsync"/> does anybody see a position.</summary>
    public Task StartAsync(Guid shipmentId, CancellationToken ct) => notes.AddAsync(TripKind, shipmentId.ToString(), text: null, LongestTrip, most: 1, ct);

    public async Task<bool> IsTripAsync(Guid shipmentId, CancellationToken ct) => await notes.FindLatestAsync(TripKind, shipmentId.ToString(), ct) is not null;

    public Task ShareAsync(Guid shipmentId, Position position, CancellationToken ct) =>
        notes.AddAsync(Kind, shipmentId.ToString(), JsonSerializer.Serialize(position), Lifetime, most: 1, ct);

    public async Task<Position?> FindAsync(Guid shipmentId, CancellationToken ct) =>
        await notes.FindLatestAsync(Kind, shipmentId.ToString(), ct) is { Text: { } text } ? JsonSerializer.Deserialize<Position>(text) : null;

    /// <summary>Ends the trip.</summary>
    public async Task ClearAsync(Guid shipmentId, CancellationToken ct)
    {
        // First the trip, so a position that arrives now is refused.
        await notes.ClearAsync(TripKind, shipmentId.ToString(), ct);
        await notes.ClearAsync(Kind, shipmentId.ToString(), ct);
    }
}
