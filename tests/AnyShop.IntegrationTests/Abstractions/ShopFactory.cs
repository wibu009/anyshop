using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using AnyShop.Common.Application.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Logging;

namespace AnyShop.IntegrationTests.Abstractions;

/// <summary>Starts the real application on a test database.</summary>
public sealed class ShopFactory(string connectionString) : WebApplicationFactory<Program>
{
    public const string OwnerEmail = "test.owner@example.test";
    public const string OwnerPassword = "test-owner-password";

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new DecimalStringConverter(), new JsonStringEnumConverter() },
    };

    public string EnvironmentName { get; init; } = "Testing";
    public Dictionary<string, string> Settings { get; init; } = [];

    public ILoggerProvider? Log { get; init; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(EnvironmentName);
        builder.UseSetting("ConnectionStrings:AnyShop", connectionString);
        builder.UseSetting("SampleData:AiAgentAccounts", "false");
        builder.UseSetting("Owner:Email", OwnerEmail);
        builder.UseSetting("Owner:Password", OwnerPassword);
        builder.ConfigureLogging(logging =>
        {
            logging.ClearProviders();
            if (Log is not null)
            {
                logging.AddProvider(Log);
            }
        });
        foreach (var (key, value) in Settings)
        {
            builder.UseSetting(key, value);
        }
    }

    /// <summary>Uses HTTPS, because the session cookie is only sent over HTTPS outside Development.</summary>
    public HttpClient CreateBrowser() =>
        CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

    public async Task<HttpClient> SignInAsync(string email = OwnerEmail, string password = OwnerPassword)
    {
        var client = CreateBrowser();
        var response = await client.PostAsJsonAsync("/api/auth/sign-in", new { email, password });
        response.EnsureSuccessStatusCode();
        return client;
    }
}
