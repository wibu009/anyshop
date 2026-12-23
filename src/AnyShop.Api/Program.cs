using System.Text.Json.Serialization;
using AnyShop.Api;
using AnyShop.Modules.Catalog;
using AnyShop.Modules.Inventory;
using AnyShop.Modules.Orders;
using AnyShop.Modules.Payments;
using AnyShop.Shared;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("AnyShop")
    ?? throw new InvalidOperationException("Set the connection string ConnectionStrings:AnyShop.");
builder.Services.AddAnyShopDatabase(connectionString);
builder.Services.AddSingleton(Currency.FromCode(builder.Configuration["Shop:Currency"]));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddCatalog().AddInventory().AddPayments().AddOrders();

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ErrorHandler>();
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new DecimalStringConverter());
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false));
});

var app = builder.Build();

await Startup.PrepareDatabaseAsync(app);

app.UseExceptionHandler();
app.UseStatusCodePages();

var api = app.MapGroup("/api");
api.MapCatalog();
api.MapInventory();
api.MapOrders();

app.Run();

public partial class Program;
