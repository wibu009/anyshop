using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Storefront.Domain.Design;

namespace AnyShop.Modules.Storefront.Application.Design.GetDesignFields;

internal sealed class GetDesignFieldsQueryHandler : IQueryHandler<GetDesignFieldsQuery, DesignFieldsResponse>
{
    private static readonly DesignFieldsResponse Fields = new(
        [.. ThemeDefinition.Fields.Select(FieldResponse.From)], [.. PageDefinition.Fields.Select(FieldResponse.From)],
        [.. EventDefinition.Fields.Select(FieldResponse.From)],
        [.. BlockDefinition.All.Select(b => new BlockResponse(b.Type, b.Name, b.Description, [.. b.Fields.Select(FieldResponse.From)]))], PageDefinition.MaxBlocks);

    public Task<Result<DesignFieldsResponse>> HandleAsync(GetDesignFieldsQuery query, CancellationToken ct) => Task.FromResult(Result.From(Fields));
}
