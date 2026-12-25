using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Modules.Storefront.Domain.Designer;

namespace AnyShop.Modules.Storefront.Application.Designer;

[OwnerOnly]
public sealed record GetDesignersQuery : IQuery<DesignersResponse>;

/// <param name="CanKeepSecrets">False if the server has no key to encrypt with.</param>
/// <param name="Providers">To choose from, with models to begin with.</param>
public sealed record DesignersResponse(bool CanKeepSecrets, IReadOnlyList<AiProvider> Providers, IReadOnlyList<DesignerResponse> Designers);

/// <param name="DoneToday">How many wishes it began in the last 24 hours.</param>
/// <param name="Problem">Why it does not work.</param>
public sealed record DesignerResponse(
    Guid Id, string Name, string Style, string Provider, string? Address, string Model, int MostPerDay, int DoneToday, bool IsPaused, string? Problem, DateTimeOffset CreatedAt);

/// <summary>Employs an AI, or changes one. The server tries the key before it saves anything.</summary>
/// <param name="Id">Made by the browser, so sending twice does not employ two.</param>
/// <param name="Key">Empty to keep the one that is saved. A new provider or address always needs a new one.</param>
[OwnerOnly]
[Confirmed]
[PausedInEmergency]
public sealed record SaveDesignerCommand(Guid Id, string? Name, string? Style, string? Provider, string? Address, string? Model, string? Key, int? MostPerDay) : ICommand<DesignersResponse>;

/// <summary>Forgets the key. What it did stays in the history.</summary>
[OwnerOnly]
[Confirmed]
public sealed record RemoveDesignerCommand(Guid Id) : ICommand<DesignersResponse>;

/// <summary>A break costs nothing and needs no confirmation, because it has to be quick.</summary>
[OwnerOnly]
public sealed record PauseDesignerCommand(Guid Id) : ICommand<DesignersResponse>;

/// <summary>From here on it costs money again.</summary>
[OwnerOnly]
[Confirmed]
[PausedInEmergency]
public sealed record CallDesignerBackCommand(Guid Id) : ICommand<DesignersResponse>;

/// <summary>Asks the provider which models this key can use, so the list is never older than today.</summary>
/// <param name="Id">Of an AI employee whose saved key to use, if <paramref name="Key"/> is empty.</param>
[OwnerOnly]
[Confirmed]
[PausedInEmergency]
public sealed record FindModelsCommand(Guid? Id, string? Provider, string? Address, string? Key) : ICommand<IReadOnlyList<string>>;
