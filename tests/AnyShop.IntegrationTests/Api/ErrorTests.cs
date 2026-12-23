using System.Collections.Concurrent;
using System.Net;
using System.Text;
using AnyShop.IntegrationTests.Abstractions;
using Microsoft.Extensions.Logging;

namespace AnyShop.IntegrationTests.Api;

public sealed class ErrorTests(Shop shop) : IClassFixture<Shop>
{
    [Theory]
    [InlineData("/api/counter-sales", """{"id":"11111111-1111-1111-1111-111111111111","expectedTotal":"0","lines":[null]}""")]
    [InlineData("/api/counter-sales/quote", """{"lines":[null]}""")]
    [InlineData("/api/goods-receipts", """{"id":"11111111-1111-1111-1111-111111111111","lines":[null]}""")]
    [InlineData("/api/returns", """{"id":"11111111-1111-1111-1111-111111111111","orderLineIds":[null]}""")]
    [InlineData("/api/configuration/drafts", """{"title":"x","changes":[null]}""")]
    [InlineData("/api/configuration/drafts", """{"title":"x\u0000","changes":[]}""")]
    [InlineData("/api/configuration/drafts", """{"title":"x","changes":[{"section":"productTypes","key":"x","value":{"name":"\u0000"}}]}""")]
    [InlineData("/api/configuration/drafts", """{"title":"x","changes":[{"section":"productTypes","key":"x","value":[]}]}""")]
    [InlineData("/api/configuration/drafts", """{"title":"x","changes":[{"section":"productTypes","key":"x","value":{"name":"a","name":"b"}}]}""")]
    [InlineData("/api/configuration/drafts", """{"title":"x","changes":[{"section":"productTypes","key":"x","value":{"name":"\ud800"}}]}""")]
    [InlineData("/api/configuration/drafts", """{"title":"\ud800","changes":[]}""")]
    [InlineData("/api/configuration/drafts", """{"title":"x","changes":[{"section":"productTypes","key":"x","value":{"name":1e400000}}]}""")]
    [InlineData("/api/configuration/drafts", """{"title":"x","changes":[{"section":"productTypes","key":"x","value":{"a":{"a":{"a":{"a":{"a":{"a":{"a":{"a":{"a":{"a":1}}}}}}}}}}}]}""")]
    [InlineData("/api/auth/sign-in", """{"email":"x\u0000","password":"x"}""")]
    [InlineData("/api/counter-sales", "null")]
    [InlineData("/api/counter-sales", "{")]
    public async Task Malformed_requests_are_the_clients_fault(string path, string body)
    {
        var response = await shop.Owner.PostAsync(path, new StringContent(body, Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task An_unexpected_error_is_logged()
    {
        await using var database = await TestDatabase.CreateAsync();
        var log = new CapturedLog();
        await using var factory = new ShopFactory(database.ConnectionString) { Log = log };
        var owner = await factory.SignInAsync();
        await database.ExecuteAsync("ALTER TABLE locations RENAME TO gone");
        log.Errors.Clear();

        var response = await owner.GetAsync("/api/locations");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Contains(log.Errors, e => e.Contains("Unexpected error in GET /api/locations"));
    }

    private sealed class CapturedLog : ILoggerProvider, ILogger
    {
        public ConcurrentBag<string> Errors { get; } = [];
        public ILogger CreateLogger(string categoryName) => this;
        public void Dispose() { }
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Error;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (IsEnabled(logLevel))
            {
                Errors.Add(formatter(state, exception));
            }
        }
    }
}
