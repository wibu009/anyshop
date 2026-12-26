using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Modules.Catalog.Application;
using AnyShop.Modules.Catalog.Domain.Categories;
using AnyShop.Modules.Catalog.Domain.Prices;
using AnyShop.Modules.Catalog.Domain.ProductTypes;
using AnyShop.Modules.Catalog.Domain.Products;
using AnyShop.Modules.Catalog.Domain.Recipes;
using AnyShop.Modules.Catalog.Infrastructure.Categories;
using AnyShop.Modules.Catalog.Infrastructure.Prices;
using AnyShop.Modules.Catalog.Infrastructure.ProductTypes;
using AnyShop.Modules.Catalog.Infrastructure.Products;
using AnyShop.Modules.Catalog.Infrastructure.Recipes;
using Microsoft.Extensions.DependencyInjection;

namespace AnyShop.Modules.Catalog.Infrastructure;

public static class CatalogModule
{
    public static IServiceCollection AddCatalogModule(this IServiceCollection services) =>
        services
            .AddCatalogApplication()
            .AddEndpoints(Presentation.AssemblyReference.Assembly)
            .AddScoped<IProductTypeRepository, ProductTypeRepository>()
            .AddScoped<ICategoryRepository, CategoryRepository>()
            .AddScoped<IProductImportRepository, ProductImportRepository>()
            .AddScoped<IRecipeRepository, RecipeRepository>()
            .AddScoped<ISpecialPriceRepository, SpecialPriceRepository>()
            .AddScoped<IProductRepository, ProductRepository>();
}
