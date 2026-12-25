using System.Text.Json.Nodes;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Modules.Storefront.Domain.Design;

namespace AnyShop.Modules.Storefront.Application.Design.GetDesignFields;

/// <summary>What can be designed. The screens for the theme and the pages are made from it.</summary>
[Requires(Permission.PrepareConfiguration)]
public sealed record GetDesignFieldsQuery : IQuery<DesignFieldsResponse>;

/// <param name="MostBlocks">So many fit on one page.</param>
public sealed record DesignFieldsResponse(IReadOnlyList<FieldResponse> Theme, IReadOnlyList<FieldResponse> Page, IReadOnlyList<FieldResponse> Event,
    IReadOnlyList<BlockResponse> Blocks, int MostBlocks);

public sealed record BlockResponse(string Type, string Name, string Description, IReadOnlyList<FieldResponse> Fields);

/// <param name="Fields">The fields of one item of a list.</param>
/// <param name="OnlyIf">The input is only shown while another field has one of these values.</param>
public sealed record FieldResponse(
    string Key, string Name, string Group, string Description, string Kind, JsonNode Default, IReadOnlyList<ChoiceResponse>? Choices, decimal? Min,
    decimal? Max, decimal? Step, string? Unit, int? MaxLength, int? MaxItems, IReadOnlyList<FieldResponse>? Fields, Condition? OnlyIf)
{
    internal static FieldResponse From(Field f) => new(f.Key, f.Name, f.Group, f.Description, f.Kind, f.Default,
        (f as ChoiceField)?.Choices.Select(c => new ChoiceResponse(c.Value, c.Name)).ToList(), (f as NumberField)?.Min, (f as NumberField)?.Max,
        (f as NumberField)?.Step, (f as NumberField)?.Unit, (f as TextField)?.MaxLength, (f as ListField)?.MaxItems,
        (f as ListField)?.Fields.Select(From).ToList(), f.OnlyIf);
}

public sealed record ChoiceResponse(string Value, string Name);
