using System.Text.Json.Nodes;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Configuration.Application.Versions.GetSchema;

public sealed record GetSchemaQuery : IQuery<IReadOnlyList<SectionSchemaResponse>>;

public sealed record SectionSchemaResponse(string Section, string Description, string KeyRequirement, JsonObject ItemSchema);
