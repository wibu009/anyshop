using AnyShop.Common.Application.Access;

namespace AnyShop.Modules.Configuration.Application.Drafts.MoveDraft;

/// <summary>Puts the changes of an outdated draft on top of the version that is published now.</summary>
[Requires(Permission.PrepareConfiguration)]
public sealed record MoveDraftCommand(Guid Id, int Revision) : DraftCommand(Id, Revision);
