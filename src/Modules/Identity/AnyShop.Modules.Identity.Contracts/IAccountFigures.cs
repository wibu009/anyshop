using AnyShop.Common.Domain;

namespace AnyShop.Modules.Identity.Contracts;

/// <summary>What accounts did, in numbers. Every module says it about its own records.</summary>
public interface IAccountFigures
{
    Task<IReadOnlyList<AccountFigure>> GetAsync(Guid actorId, DateTimeOffset since, CancellationToken ct);

    /// <summary>Money that left the shop or never came in, by account. Too much of it can mean that somebody else uses the account.</summary>
    Task<IReadOnlyList<GivenAway>> GetGivenAwayAsync(DateTimeOffset since, CancellationToken ct);
}

/// <param name="Name">For people, for example "Sales".</param>
public sealed record AccountFigure(string Name, int Count, decimal? Amount = null);

/// <param name="Name">For people, for example "paid money back".</param>
public sealed record GivenAway(string Name, Actor Actor, int Count, decimal Amount);
