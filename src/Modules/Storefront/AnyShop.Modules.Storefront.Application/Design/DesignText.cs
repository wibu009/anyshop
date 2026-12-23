using System.Text.Json.Nodes;
using AnyShop.Common.Domain;
using AnyShop.Modules.Storefront.Domain.Design;

namespace AnyShop.Modules.Storefront.Application.Design;

/// <summary>Shows a value to the person who approves it.</summary>
internal static class DesignText
{
    public static string Show(Field field, JsonNode? value) => (field, value) switch
    {
        (_, null) => "Empty",
        (ChoiceField choice, _) => choice.Choices.First(c => c.Value == value.ToString()).Name,
        (YesNoField, _) => value.GetValue<bool>() ? "Yes" : "No",
        (NumberField number, _) => $"{DecimalText.Format(value.GetValue<decimal>())}{number.Unit}",
        (ListField list, JsonArray items) => items.Count == 0 ? "Empty" : string.Join(" | ", items.Select(item => string.Join(", ",
            list.Fields.Where(f => !JsonNode.DeepEquals(item![f.Key], f.Default)).Select(f => Show(f, item![f.Key]))))),
        _ => value.ToString() is { Length: > 0 } text ? text : "Empty",
    };
}
