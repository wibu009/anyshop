using AnyShop.Common.Application;
using AnyShop.Modules.Accounting.Application.Expenses;
using AnyShop.Modules.Accounting.Application.Money;
using AnyShop.Modules.Accounting.Application.Packs;
using AnyShop.Modules.Accounting.Contracts;
using AnyShop.Modules.Configuration.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace AnyShop.Modules.Accounting.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddAccountingApplication(this IServiceCollection services) => services
        .AddHandlers(typeof(DependencyInjection).Assembly)
        .AddScoped<IConfigurationSection, BooksSection>()
        .AddScoped<IBookSource, ExpenseBook>()
        .AddScoped<IBookSource, MoneyMoveBook>()
        .AddScoped<ISupplierPayments, SupplierPayments>()
        .AddScoped<MoneyDesk>()
        .AddScoped<PackLibrary>()
        .AddScoped<BookKeeper>();
}
