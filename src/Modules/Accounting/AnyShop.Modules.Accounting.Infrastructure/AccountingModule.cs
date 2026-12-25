using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Modules.Accounting.Application;
using AnyShop.Modules.Accounting.Application.Invoices;
using AnyShop.Modules.Accounting.Domain;
using AnyShop.Modules.Accounting.Domain.Invoices;
using AnyShop.Modules.Accounting.Infrastructure.Invoices;
using Microsoft.Extensions.DependencyInjection;

namespace AnyShop.Modules.Accounting.Infrastructure;

public static class AccountingModule
{
    public static IServiceCollection AddAccountingModule(this IServiceCollection services, InvoiceOptions invoices)
    {
        services.AddHttpClient<ViettelHttp>(http => (http.Timeout, http.MaxResponseContentBufferSize) = (TimeSpan.FromSeconds(30), ViettelHttp.MostBytes))
            // An address that is not in the configuration of the server is never called, also not by a redirect.
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false });
        return services
            .AddAccountingApplication()
            .AddEndpoints(Presentation.AssemblyReference.Assembly)
            .AddScoped<IBookRepository, BookRepository>()
            .AddSingleton(invoices)
            .AddSingleton(new InvoiceRules(invoices.Simulator is not null))
            .AddSingleton<ViettelTokens>()
            .AddScoped<IInvoiceProvider, ViettelInvoices>()
            .AddScoped<IInvoiceRepository, InvoiceRepository>();
    }
}
