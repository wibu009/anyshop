using AnyShop.Common.Application.Data;

namespace AnyShop.Modules.Identity.Infrastructure.Passkeys;

/// <summary>
/// Remembers what the server asked a browser, until the answer arrives. An answer counts once and only for a few minutes.
/// The answer can reach another server than the question.
/// </summary>
internal sealed class ChallengeStore(ITemporaryNotes notes)
{
    private const int MaxOpen = 10_000;
    private const int MaxOpenPerUser = 10;
    private const string Visitors = "";
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);

    /// <summary>
    /// The number is limited. Visitors without an account share one limit and every account has its own, so a flood of
    /// visitors never pushes out what a signed-in person is doing.
    /// </summary>
    public Task<Guid> AddAsync(ChallengePurpose purpose, Guid? userId, string? state) =>
        notes.AddAsync(KindOf(purpose), OwnerOf(userId), state, Lifetime, userId is null ? MaxOpen : MaxOpenPerUser, CancellationToken.None);

    /// <returns>Nothing if the challenge is unknown, used, too old, or was made for something else.</returns>
    public Task<TemporaryNote?> TakeAsync(Guid id, ChallengePurpose purpose, Guid? userId) =>
        notes.TakeAsync(id, KindOf(purpose), OwnerOf(userId), CancellationToken.None);

    private static string KindOf(ChallengePurpose purpose) => $"passkey:{purpose}";

    private static string OwnerOf(Guid? userId) => userId?.ToString() ?? Visitors;
}
