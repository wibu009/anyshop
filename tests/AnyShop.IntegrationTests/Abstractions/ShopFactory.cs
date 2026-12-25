using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using AnyShop.Common.Application.Serialization;
using AnyShop.Common.Infrastructure.Outbox;
using AnyShop.Modules.Identity.Application.Abstractions;
using AnyShop.Modules.Identity.Contracts;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace AnyShop.IntegrationTests.Abstractions;

/// <summary>Starts the real application on a test database.</summary>
public sealed class ShopFactory(string connectionString) : WebApplicationFactory<Program>
{
    public const string OwnerEmail = "test.owner@example.test";
    public const string OwnerPassword = "lamp-river-cousin-seven";

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new DecimalStringConverter(), new JsonStringEnumConverter() },
    };

    public string EnvironmentName { get; init; } = "Testing";
    public Dictionary<string, string> Settings { get; init; } = [];

    public ILoggerProvider? Log { get; init; }

    /// <summary>Plays the AI providers, by the name of the HTTP client.</summary>
    public Func<string, HttpMessageHandler>? Ai { get; init; }

    /// <summary>Receives what the shop sends to its owner.</summary>
    public Mailbox Mailbox { get; } = new();

    /// <summary>Sends real email, to the server in the settings.</summary>
    public bool UsesRealMail { get; init; }
    public TestClock Clock { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(EnvironmentName);
        builder.UseSetting("ConnectionStrings:AnyShop", connectionString);
        builder.UseSetting("SampleData:AiAgentAccounts", "false");
        // A test can still take the key away.
        builder.UseSetting("Secrets:Key", Convert.ToBase64String(new byte[32]));
        foreach (var limit in new[] { "Read", "PageHead", "Picture", "Order", "Guess", "SignIn" })
        {
            // All tests come from the same address. The test for the limits sets its own.
            builder.UseSetting($"RateLimits:{limit}", "1000000");
        }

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
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<TimeProvider>(Clock);
            // The tests do this work themselves, so they decide when it happens.
            services.Remove(services.Single(s => s.ImplementationType == typeof(OutboxWorker)));
            services.Remove(services.Single(s => s.ImplementationType?.Name == "DesignerService"));
            services.Remove(services.Single(s => s.ImplementationType?.Name == "AuditCopyService"));
            foreach (var name in Ai is null ? [] : (string[])["ai-known", "ai-public", "ai-local"])
            {
                services.AddHttpClient(name).ConfigurePrimaryHttpMessageHandler(() => Ai!(name));
            }
            if (!UsesRealMail)
            {
                services.AddSingleton<IMessageChannel>(Mailbox);
                services.AddSingleton<IMail>(Mailbox);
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
