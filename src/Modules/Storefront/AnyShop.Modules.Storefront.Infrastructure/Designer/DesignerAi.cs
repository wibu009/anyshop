using System.ClientModel;
using System.ClientModel.Primitives;
using System.ComponentModel;
using System.Net;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Storefront.Application.Designer;
using AnyShop.Modules.Storefront.Domain.Designer;
using AnyShop.Modules.Storefront.Infrastructure.Media;
using Anthropic;
using Anthropic.Exceptions;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using OpenAI;

namespace AnyShop.Modules.Storefront.Infrastructure.Designer;

/// <summary>Talks to the provider that the owner chose. All of them look the same behind <see cref="IChatClient"/>.</summary>
internal sealed partial class DesignerAi(IHttpClientFactory http, ILogger<DesignerAi> logger) : IDesignerAi
{
    /// <summary>Every round costs money. A normal wish needs five to ten.</summary>
    private const int MostRounds = 30;
    private const int MostTokens = 16_000;

    /// <summary>For the addresses that the owner typed in: they never lead into the network of the server.</summary>
    public const string PublicOnly = "ai-public";
    public const string Known = "ai-known";

    public Task<Result> TryAsync(DesignerSetup setup, CancellationToken ct) => GuardAsync(async () =>
    {
        using var chat = Connect(setup);
        await chat.GetResponseAsync("Answer with the word yes.", new ChatOptions { MaxOutputTokens = 2_000 }, ct);
    }, ct);

    public Task<Result> WorkAsync(DesignerSetup setup, string instructions, string task, DesignerTools tools, CancellationToken ct) => GuardAsync(async () =>
    {
        using var chat = new FunctionInvokingChatClient(Connect(setup)) { MaximumIterationsPerRequest = MostRounds, MaximumConsecutiveErrorsPerRequest = 3 };
        await chat.GetResponseAsync(
            [new ChatMessage(ChatRole.System, instructions), new ChatMessage(ChatRole.User, task)],
            new ChatOptions { MaxOutputTokens = MostTokens, AllowMultipleToolCalls = false, Tools = [.. Describe(tools)] }, ct);
    }, ct);

    private static IEnumerable<AITool> Describe(DesignerTools tools)
    {
        yield return AIFunctionFactory.Create((CancellationToken ct) => tools.ReadDesignAsync(ct), "read_design", "The look, the pages and the events of the draft as they are now.");
        yield return AIFunctionFactory.Create(
            ([Description("theme, pages or events")] string section, [Description("For pages: the kinds of blocks to explain in full, such as hero.")] string[]? blocks, CancellationToken ct) =>
                tools.ReadSchemaAsync(section, blocks, ct), "read_schema", "Explains what a section can contain.");
        yield return AIFunctionFactory.Create((CancellationToken ct) => tools.ListPicturesAsync(ct), "list_pictures", "The pictures of the shop, newest first. Use their IDs.");
        yield return AIFunctionFactory.Create(
            ([Description("An https address of a JPEG, PNG, WebP or GIF of at most 1 MB.")] string address, [Description("What it shows, for people who cannot see it.")] string description, CancellationToken ct) =>
                tools.AddPictureAsync(address, description, ct), "add_picture", "Adds a picture from a public website that the shop may use.");
        yield return AIFunctionFactory.Create((int revision, List<ItemEdit> edits, CancellationToken ct) => tools.EditAsync(revision, edits, ct), "edit_design",
            "Changes parts of the draft. Answers with the new revision and the problems that you have to fix.");
        yield return AIFunctionFactory.Create(async (string answer, CancellationToken ct) =>
        {
            var said = await tools.FinishAsync(answer, ct);
            if (tools.IsDone && FunctionInvokingChatClient.CurrentContext is { } context)
            {
                // Nobody needs another answer, and it would cost money.
                context.Terminate = true;
            }

            return said;
        }, "finish", "Tells the person what you changed. Call it once, at the end.");
    }

    private IChatClient Connect(DesignerSetup setup) => setup.Provider switch
    {
        // Everything is set here, so no variable of the server sends the key of the shop elsewhere.
        AiProvider.Anthropic => new AnthropicClient { ApiKey = setup.Key, AuthToken = null, BaseUrl = "https://api.anthropic.com", HttpClient = http.CreateClient(Known) }
           .AsIChatClient(setup.Model, defaultMaxOutputTokens: MostTokens),
        AiProvider.OpenAi => OpenAi(setup, new Uri("https://api.openai.com/v1"), Known),
        _ => OpenAi(setup, setup.Address!, PublicOnly),
    };

    private IChatClient OpenAi(DesignerSetup setup, Uri address, string client) =>
        new OpenAIClient(new ApiKeyCredential(setup.Key), new OpenAIClientOptions { Endpoint = address, Transport = new HttpClientPipelineTransport(http.CreateClient(client)) })
            .GetChatClient(setup.Model).AsIChatClient();

    /// <summary>The words of a provider can repeat parts of the key or of a request, so people only read ours.</summary>
    private async Task<Result> GuardAsync(Func<Task> work, CancellationToken ct)
    {
        try
        {
            await work();
            return Result.Success;
        }
        catch (Exception e) when (!ct.IsCancellationRequested && e is not DesignerStoppedException)
        {
            var status = e switch
            {
                AnthropicApiException a => a.StatusCode,
                ClientResultException o => (HttpStatusCode)o.Status,
                _ => default,
            };
            LogRefused((int)status, e.GetType().Name);
            return status switch
            {
                HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => DesignerErrors.BadKey,
                HttpStatusCode.NotFound => DesignerErrors.BadModel,
                HttpStatusCode.PaymentRequired or HttpStatusCode.TooManyRequests => DesignerErrors.NoMoney,
                _ => DesignerErrors.NoAnswer,
            };
        }
    }

    [LoggerMessage(LogLevel.Warning, "The AI provider refused with status {Status} ({Kind})")]
    private partial void LogRefused(int status, string kind);
}
