using System.Text.Json;
using System.Text.Json.Nodes;
using AnyShop.Shared;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace AnyShop.Modules.Catalog;

public sealed record AttributeInput(string? Name, AttributeKind? Kind, bool Required, List<string>? Choices);
public sealed record CreateProductTypeRequest(string? Name, List<AttributeInput>? Attributes);
public sealed record ProductTypeResponse(
    Guid Id, string Name, string TrackingMode, IReadOnlyList<AttributeDefinition> Attributes);

public sealed record CreateProductRequest(
    Guid ProductTypeId, string? Name, Dictionary<string, JsonElement>? Attributes, string? Sku, decimal? Price);
public sealed record ProductResponse(
    Guid Id, Guid ProductTypeId, string Name, JsonObject Attributes, IReadOnlyList<VariantResponse> Variants);
public sealed record VariantResponse(Guid Id, string Sku, decimal Price, decimal AverageCost);
public sealed record ChangePriceRequest(decimal? Price);

public static class CatalogModule
{
    private const int MaxAttributes = 50;

    public static IServiceCollection AddCatalog(this IServiceCollection services) =>
        services.AddScoped<ICatalog, CatalogService>();

    public static void MapCatalog(this IEndpointRouteBuilder api)
    {
        api.MapGet("/product-types", ListTypesAsync);
        api.MapPost("/product-types", CreateTypeAsync);
        api.MapGet("/products", ListProductsAsync);
        api.MapPost("/products", CreateProductAsync);
        api.MapPut("/variants/{id:guid}/price", ChangePriceAsync);
    }

    private static async Task<IResult> ListTypesAsync(AnyShopDbContext db, CancellationToken ct)
    {
        var types = await db.Set<ProductType>().AsNoTracking().OrderBy(t => t.Name).ToListAsync(ct);
        return Results.Ok(types.Select(ToResponse));
    }

    private static async Task<IResult> CreateTypeAsync(
        CreateProductTypeRequest request, AnyShopDbContext db, CancellationToken ct)
    {
        var checks = new InputChecks();
        var name = checks.Text(request.Name, "name", "Name", 100);
        var inputs = InputChecks.Items(request.Attributes, "attributes");
        checks.That(inputs.Count <= MaxAttributes, "attributes", $"A product type can have at most {MaxAttributes} attributes.");

        var attributes = new List<AttributeDefinition>();
        foreach (var (index, input) in inputs.Take(MaxAttributes).Index())
        {
            var field = $"attributes.{index}";
            var attributeName = checks.Text(input.Name, field, "Attribute name", 100);
            checks.That(!attributes.Any(a => string.Equals(a.Name, attributeName, StringComparison.OrdinalIgnoreCase)),
                field, $"The attribute \"{attributeName}\" appears twice.");
            checks.That(input.Kind is { } k && Enum.IsDefined(k), field, "Choose what kind of value the attribute holds.");

            var choices = input.Kind == AttributeKind.Choice
                ? (input.Choices ?? []).Select(c => c?.Trim() ?? "").Where(c => c.Length > 0).Distinct().ToList()
                : [];
            checks.That(input.Kind != AttributeKind.Choice || choices.Count > 0, field,
                $"Add at least one choice for \"{attributeName}\".");
            checks.That(choices.Count <= 100 && choices.All(c => c.Length <= 100), field,
                "An attribute can have at most 100 choices of 100 characters each.");
            attributes.Add(new AttributeDefinition($"a{index + 1}", attributeName, input.Kind ?? default, input.Required, choices));
        }

        checks.ThrowIfAny();

        var type = new ProductType
        {
            Id = Guid.CreateVersion7(), Name = name, TrackingMode = TrackingMode.Quantity, Attributes = attributes,
        };
        db.Add(type);
        await SaveUniqueAsync(db, CatalogConstraints.UniqueTypeName, "name",
            $"A product type named \"{name}\" already exists.", ct);
        return Results.Created($"/api/product-types/{type.Id}", ToResponse(type));
    }

    private static async Task<IResult> ListProductsAsync(AnyShopDbContext db, CancellationToken ct)
    {
        var products = await db.Set<Product>().AsNoTracking()
            .Include(p => p.Variants).OrderBy(p => p.Name).ThenBy(p => p.Id).ToListAsync(ct);
        return Results.Ok(products.Select(ToResponse));
    }

    private static async Task<IResult> CreateProductAsync(
        CreateProductRequest request, AnyShopDbContext db, Currency currency, CancellationToken ct)
    {
        var type = await db.Set<ProductType>().AsNoTracking().SingleOrDefaultAsync(t => t.Id == request.ProductTypeId, ct)
            ?? throw new InvalidInputException(new Dictionary<string, string> { ["productTypeId"] = "Choose a product type." });

        var checks = new InputChecks();
        var name = checks.Text(request.Name, "name", "Name", 200);
        var sku = checks.Text(request.Sku, "sku", "SKU", 64).ToUpperInvariant();
        currency.CheckUnitAmount(checks, request.Price, "price", "Price");
        var attributes = AttributeValues.Validate(type.Attributes, request.Attributes, checks);
        checks.ThrowIfAny();

        var product = new Product
        {
            Id = Guid.CreateVersion7(), ProductTypeId = type.Id, Name = name, Attributes = attributes,
        };
        product.Variants.Add(new Variant { Id = Guid.CreateVersion7(), Sku = sku, Price = request.Price!.Value });
        db.Add(product);
        await SaveUniqueAsync(db, CatalogConstraints.UniqueSku, "sku", $"The SKU \"{sku}\" is already in use.", ct);
        return Results.Created($"/api/products/{product.Id}", ToResponse(product));
    }

    private static async Task<IResult> ChangePriceAsync(
        Guid id, ChangePriceRequest request, AnyShopDbContext db, Currency currency, CancellationToken ct)
    {
        var checks = new InputChecks();
        currency.CheckUnitAmount(checks, request.Price, "price", "Price");
        checks.ThrowIfAny();

        var variant = await db.Set<Variant>().SingleOrDefaultAsync(v => v.Id == id, ct)
            ?? throw RuleException.NotFound("This product no longer exists.");
        variant.Price = request.Price!.Value;
        await db.SaveChangesAsync(ct);
        return Results.Ok(ToResponse(variant));
    }

    /// <summary>Lets the database decide about duplicates, so two requests at once cannot both pass.</summary>
    private static async Task SaveUniqueAsync(
        AnyShopDbContext db, string constraint, string field, string message, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
        } inner && inner.ConstraintName == constraint)
        {
            throw new InvalidInputException(new Dictionary<string, string> { [field] = message });
        }
    }

    private static ProductTypeResponse ToResponse(ProductType type) =>
        new(type.Id, type.Name, type.TrackingMode.ToString(), type.Attributes);

    private static ProductResponse ToResponse(Product product) =>
        new(product.Id, product.ProductTypeId, product.Name, product.Attributes, [.. product.Variants.Select(ToResponse)]);

    private static VariantResponse ToResponse(Variant variant) => new(variant.Id, variant.Sku, variant.Price, variant.AverageCost);
}
