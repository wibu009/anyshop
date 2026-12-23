using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Configuration.Contracts;

namespace AnyShop.Modules.Configuration.Application.Versions.GetSchema;

internal sealed class GetSchemaQueryHandler(ConfigurationEngine engine) : IQueryHandler<GetSchemaQuery, IReadOnlyList<SectionSchemaResponse>>
{
    public Task<Result<IReadOnlyList<SectionSchemaResponse>>> HandleAsync(GetSchemaQuery query, CancellationToken ct) =>
        Task.FromResult(Result.From<IReadOnlyList<SectionSchemaResponse>>(
            [.. engine.Sections.Select(s => new SectionSchemaResponse(s.Name, s.Description, ConfigurationKey.Requirement, s.ItemSchema))]));
}
