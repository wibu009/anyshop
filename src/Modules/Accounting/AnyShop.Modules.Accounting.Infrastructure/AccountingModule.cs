using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Modules.Accounting.Application;
using AnyShop.Modules.Accounting.Domain;
using Microsoft.Extensions.DependencyInjection;

namespace AnyShop.Modules.Accounting.Infrastructure;

public static class AccountingModule
{
    public static IServiceCollection AddAccountingModule(this IServiceCollection services) => services
        .AddAccountingApplication()
        .AddEndpoints(Presentation.AssemblyReference.Assembly)
        .AddScoped<IBookRepository, BookRepository>();
}
