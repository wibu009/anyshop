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
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(3);

    public Task ShareAsync(Guid shipmentId, Position position, CancellationToken ct) =>
        notes.AddAsync(Kind, shipmentId.ToString(), JsonSerializer.Serialize(position), Lifetime, most: 1, ct);

    public async Task<Position?> FindAsync(Guid shipmentId, CancellationToken ct) =>
        await notes.FindLatestAsync(Kind, shipmentId.ToString(), ct) is { Text: { } text } ? JsonSerializer.Deserialize<Position>(text) : null;

    public Task ClearAsync(Guid shipmentId, CancellationToken ct) => notes.ClearAsync(Kind, shipmentId.ToString(), ct);
}
