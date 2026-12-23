using System.Text.Json.Serialization;
using AnyShop.Api;
using AnyShop.Modules.Catalog;
using AnyShop.Modules.Identity;
using AnyShop.Modules.Inventory;
using AnyShop.Modules.Orders;
using AnyShop.Modules.Payments;
using AnyShop.Shared;

var builder = WebApplication.CreateBuilder(args);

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
builder.Services.AddAnyShopDatabase(connectionString);
builder.Services.AddSingleton(Currency.FromCode(builder.Configuration["Shop:Currency"]));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddIdentity(identity, allowHttpCookies: builder.Environment.IsDevelopment());
builder.Services.AddCatalog().AddInventory().AddPayments().AddOrders();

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

await Startup.PrepareDatabaseAsync(app);

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseAuthentication();
app.UseAuthorization();

var api = app.MapGroup("/api");
api.MapIdentity();
api.MapCatalog();
api.MapInventory();
api.MapOrders();

app.Run();

public partial class Program;
