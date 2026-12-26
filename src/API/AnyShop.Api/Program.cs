using AnyShop.Modules.Orders.Application.Accounts;
using System.Globalization;
using System.Text.Json.Serialization;
using AnyShop.Api.Extensions;
using AnyShop.Api.Middleware;
using AnyShop.Common.Application.Serialization;
using AnyShop.Common.Domain;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Modules.Accounting.Infrastructure;
using AnyShop.Modules.Accounting.Infrastructure.Invoices;
using AnyShop.Modules.Catalog.Infrastructure;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Configuration.Infrastructure;
using AnyShop.Modules.Identity.Application.Accounts;
using AnyShop.Modules.Identity.Infrastructure;
using AnyShop.Modules.Identity.Infrastructure.Auditing;
using AnyShop.Modules.Identity.Infrastructure.Security;
using AnyShop.Modules.Inventory.Application.Locations;
using AnyShop.Modules.Inventory.Infrastructure;
using AnyShop.Modules.Orders.Infrastructure;
using AnyShop.Modules.Orders.Infrastructure.Marketplaces;
using AnyShop.Modules.Orders.Infrastructure.Online.Carriers;
using AnyShop.Modules.Payments.Infrastructure;
using AnyShop.Modules.Payments.Infrastructure.Gateways;
using AnyShop.Modules.Storefront.Infrastructure;

// Every server works the same, whatever language it has.
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
ShopFormat.CheckTimeZones();

var builder = WebApplication.CreateBuilder(args);

// No request needs more yet, and a small limit keeps one caller from filling the memory.
builder.WebHost.ConfigureKestrel(options => (options.Limits.MaxRequestBodySize, options.AddServerHeader) = (1_000_000, false));

var identity = new IdentitySettings
{
    AiAgentAccounts = builder.Configuration.GetValue<bool>(AiAgentAccounts.Setting),
    OwnerEmail = builder.Configuration["Owner:Email"],
    OwnerPassword = builder.Configuration["Owner:Password"],
};
if (identity.AiAgentAccounts && !builder.Environment.IsDevelopment())
{
    throw new InvalidOperationException(
        $"{AiAgentAccounts.Setting} is on, but the environment is {builder.Environment.EnvironmentName}. "
        + "AI agent accounts have a public password and are allowed only in Development.");
}

var connectionString = builder.Configuration.GetConnectionString("AnyShop")
    ?? throw new InvalidOperationException("Set the connection string ConnectionStrings:AnyShop.");
builder.Services.AddAnyShopDatabase(connectionString,
    builder.Configuration["Secrets:Key"] ?? (builder.Environment.IsDevelopment() ? DevelopmentSecrets.LoadOrCreateKey() : null), builder.Configuration.GetValue<int?>("Outbox:Lanes"));
builder.Services.AddSingleton(Currency.FromCode(builder.Configuration["Shop:Currency"]));
var webUrl = builder.Configuration.GetValue<Uri>("Shop:WebUrl")
    ?? throw new InvalidOperationException("Set Shop:WebUrl to the address of the web app.");
var localAi = builder.Configuration["Ai:LocalAddress"] is { Length: > 0 } local
    ? Uri.TryCreate(local, UriKind.Absolute, out var address) && (address.Scheme == Uri.UriSchemeHttp || address.Scheme == Uri.UriSchemeHttps) ? address
        : throw new InvalidOperationException("Ai:LocalAddress has to be a whole address, such as http://localhost:11434/v1.")
    : null;
var vnpay = builder.Configuration.GetSection("Gateways:Vnpay").Get<VnpayOptions>() ?? new VnpayOptions();
if (vnpay.Simulator is not null && !builder.Environment.IsDevelopment() && !builder.Environment.IsEnvironment("Testing"))
{
    throw new InvalidOperationException("Gateways:Vnpay:Simulator plays a payment gateway. Anyone could pay with it for free, so it is allowed only in Development.");
}

var carriers = builder.Configuration.GetSection("Carriers").Get<CarrierOptions>() ?? new CarrierOptions();
if (carriers.Simulator is not null && !builder.Environment.IsDevelopment() && !builder.Environment.IsEnvironment("Testing"))
{
    throw new InvalidOperationException("Carriers:Simulator plays a carrier. Nobody would ever come for a parcel, so it is allowed only in Development.");
}

var marketplaces = builder.Configuration.GetSection("Marketplaces").Get<MarketplaceOptions>() ?? new MarketplaceOptions();
if (marketplaces.Simulator is not null && !builder.Environment.IsDevelopment() && !builder.Environment.IsEnvironment("Testing"))
{
    throw new InvalidOperationException("Marketplaces:Simulator plays Shopee and TikTok Shop. Its orders are not real, so it is allowed only in Development.");
}

var invoices = builder.Configuration.GetSection("Invoices").Get<InvoiceOptions>() ?? new InvoiceOptions();
if (invoices.Simulator is not null && !builder.Environment.IsDevelopment() && !builder.Environment.IsEnvironment("Testing"))
{
    throw new InvalidOperationException("Invoices:Simulator plays a provider of electronic invoices. The tax office would never hear of them, so it is allowed only in Development.");
}

builder.Services
    .AddConfigurationModule(webUrl)
    .AddStorefrontModule(webUrl, localAi)
    .AddCatalogModule()
    .AddInventoryModule(new InventorySettings(identity.AiAgentAccounts ? ["Main shop", AiAgentAccounts.LocationName] : ["Main shop"]))
    .AddPaymentsModule(vnpay, webUrl)
    .AddOrdersModule(webUrl, carriers, marketplaces, allowHttpCookies: builder.Environment.IsDevelopment(),
        new SampleCustomer(AiAgentAccounts.CustomerEmail, identity.AiAgentAccounts ? AiAgentAccounts.CustomerCode : null))
    .AddAccountingModule(invoices)
    // After inventory, because the sample staff account needs a location.
    .AddIdentityModule(identity, builder.Configuration.GetSection("Mail").Get<MailSettings>() ?? new MailSettings(), webUrl,
        AuditCopySettings.Read(builder.Configuration["Audit:SendTo"], builder.Configuration["Audit:Key"], webUrl), allowHttpCookies: builder.Environment.IsDevelopment());

builder.Services.AddRateLimits(builder.Configuration);
builder.Services.AddHealth();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ErrorHandler>();
// Unreadable requests also go through ErrorHandler, in every environment.
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = true);
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new DecimalStringConverter());
    options.SerializerOptions.Converters.Add(new SafeStringConverter());
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false));
});

var app = builder.Build();

await app.PrepareAsync();

if (args is ["recover-owner"])
{
    // See docs/OPERATIONS.md. It runs once and does not open the shop.
    await using var scope = app.Services.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<IOwnerRecovery>().RecoverAsync(CancellationToken.None);
    Console.WriteLine("The owner can sign in with the new password. Add a passkey right afterwards.");
    return;
}

app.UseForwardedHeaders();
app.UseAnswerHeaders();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapGroup("/api").MapEndpoints();
app.MapHealth();

app.Run();

public partial class Program;
