using AnyShop.Common.Application.Access;
using AnyShop.Modules.Configuration.Contracts;

namespace AnyShop.Modules.Configuration.Application.Drafts.EditDraft;

/// <summary>Changes parts of an open draft and leaves the rest as it is.</summary>
[Requires(Permission.PrepareConfiguration)]
public sealed record EditDraftCommand(Guid Id, int Revision, List<ItemEdit>? Edits) : DraftCommand(Id, Revision);
