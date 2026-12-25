using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;

namespace AnyShop.Modules.Orders.Application.CounterSales;

internal static class SaleErrors
{
    public static Error NotByWeight(string product) =>
        Error.Conflict("not_by_weight", $"This is the label of a scale, but \"{product}\" is not sold by the kilogram.");

    public static readonly Error NothingFound = Error.NotFound("No product in stock or on sale has this code.");

    public static Error IsIngredient(VariantInfo variant) =>
        Error.Conflict("is_ingredient", $"\"{variant.Label}\" is an ingredient, so nobody sells it.");

    public static Error WrongTracking(VariantInfo variant) => Error.InvalidField("lines", variant.HasSerials
        ? $"Scan or type the serial number of \"{variant.Label}\"."
        : $"\"{variant.Label}\" has no serial numbers.");
}
