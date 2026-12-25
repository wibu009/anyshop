using AnyShop.Common.Application;
using AnyShop.Common.Application.Outbox;
using AnyShop.Modules.Accounting.Application.Expenses;
using AnyShop.Modules.Accounting.Application.Invoices;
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
        .AddScoped<BookKeeper>()
        .AddSingleton<SettingDefinition>(InvoiceSettings.ForEverySale)
        .AddSingleton<SettingDefinition>(InvoiceSettings.MinutesToWait)
        .AddScoped<IInvoices, InvoiceSignals>()
        .AddScoped<IOutboxHandler, SaleInvoiceWorker>()
        .AddScoped<IOutboxHandler, ReturnInvoiceWorker>()
        .AddScoped<IOutboxHandler, IssueInvoiceWorker>()
        .AddScoped<IOutboxHandler, AgainInvoiceWorker>()
        .AddSingleton<InvoiceLane>()
        .AddSingleton<IOutboxGate>(services => services.GetRequiredService<InvoiceLane>())
        .AddScoped<InvoiceDesk>()
        .AddScoped<InvoiceAccounts>()
        .AddScoped<InvoiceAccess>()
        .AddScoped<InvoiceReader>()
        .AddScoped<ProviderDoor>();
}
