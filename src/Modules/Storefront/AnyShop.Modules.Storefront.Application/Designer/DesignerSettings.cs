using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Modules.Storefront.Domain.Designer;

namespace AnyShop.Modules.Storefront.Application.Designer;

[OwnerOnly]
public sealed record GetDesignerQuery : IQuery<DesignerResponse>;

/// <param name="Provider">Null if there is no AI designer.</param>
/// <param name="CanKeepSecrets">False if the server has no key to encrypt with.</param>
/// <param name="Problem">Why it does not work, although it is set up.</param>
/// <param name="DoneToday">How many wishes it took in the last 24 hours.</param>
public sealed record DesignerResponse(AiProvider? Provider, string? Address, string? Model, int MostPerDay, bool CanKeepSecrets, int DoneToday, string? Problem);

/// <summary>Enters the key of an AI provider. The server tries it before it saves anything.</summary>
/// <param name="Key">Empty to keep the one that is saved. A new provider or address always needs a new one.</param>
[OwnerOnly]
[Confirmed]
public sealed record SetUpDesignerCommand(AiProvider? Provider, string? Address, string? Model, string? Key, int? MostPerDay) : ICommand<DesignerResponse>;

/// <summary>Forgets the key. Wishes wait for a worker outside again.</summary>
[OwnerOnly]
[Confirmed]
public sealed record RemoveDesignerCommand : ICommand<DesignerResponse>;
