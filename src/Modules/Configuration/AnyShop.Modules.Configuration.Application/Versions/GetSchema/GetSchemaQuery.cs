using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using System.Text.Json.Nodes;

namespace AnyShop.Modules.Configuration.Application.Versions.GetSchema;

[Requires(Permission.PrepareConfiguration)]
public sealed record GetSchemaQuery : IQuery<IReadOnlyList<SectionSchemaResponse>>;

public sealed record SectionSchemaResponse(string Section, string Description, string KeyRequirement, JsonObject ItemSchema);
