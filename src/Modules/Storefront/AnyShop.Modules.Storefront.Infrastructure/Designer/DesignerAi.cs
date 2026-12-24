using System.ComponentModel;
using System.Net;
using System.Text.Json;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Storefront.Application.Designer;
using AnyShop.Modules.Storefront.Domain.Designer;
using AnyShop.Modules.Storefront.Infrastructure.Media;
using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Messages;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace AnyShop.Modules.Storefront.Infrastructure.Designer;

/// <summary>Talks to the provider that the owner chose. All of them look the same behind <see cref="IChatClient"/>.</summary>
internal sealed partial class DesignerAi(IHttpClientFactory http, ILogger<DesignerAi> logger) : IDesignerAi
{
    /// <summary>Every round costs money. A normal wish needs five to ten.</summary>
    private const int MostRounds = 30;
    private const int MostTokens = 16_000;

    /// <summary>All that is read and written for one wish. Every round reads the whole conversation again.</summary>
    private const long MostTokensPerWish = 800_000;
    private static readonly TimeSpan MostTimePerAnswer = TimeSpan.FromMinutes(5);

    /// <summary>For the addresses that the owner typed in: they never lead into the network of the server.</summary>
    public const string PublicOnly = "ai-public";
    public const string Known = "ai-known";

    /// <summary>Only for the address in the settings of the server, which nobody can change in the browser.</summary>
    public const string Local = "ai-local";

    public Task<Result> TryAsync(DesignerSetup setup, CancellationToken ct) => GuardAsync(setup, async () =>
    {
        using var chat = new CarefulChatClient(Connect(setup), MostTokensPerWish, []);
        await chat.GetResponseAsync("Answer with the word yes.", new ChatOptions { MaxOutputTokens = MostTokens }, ct);
    }, ct);

    public Task<Result> WorkAsync(DesignerSetup setup, string instructions, string task, DesignerTools tools, CancellationToken ct) => GuardAsync(setup, async () =>
    {
        using var chat = new FunctionInvokingChatClient(new CarefulChatClient(Connect(setup), MostTokensPerWish, [TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(10)]) { Used = used => tools.Tokens += used })
        {
            MaximumIterationsPerRequest = MostRounds, MaximumConsecutiveErrorsPerRequest = 3, FunctionInvoker = (context, token) => InvokeAsync(tools, context, token),
        };
        await chat.GetResponseAsync(
            [new ChatMessage(ChatRole.System, instructions), new ChatMessage(ChatRole.User, task)],
            new ChatOptions
            {
                MaxOutputTokens = MostTokens, Tools = [.. Describe(tools)],
                // Claude reads the same beginning in every round, and that costs a tenth from the second time on.
                RawRepresentationFactory = setup.Dialect == AiDialect.Claude
                    ? _ => new MessageCreateParams { Model = setup.Model, MaxTokens = MostTokens, Messages = [], CacheControl = new CacheControlEphemeral() } : null,
            }, ct);
    }, ct);

    private static async ValueTask<object?> InvokeAsync(DesignerTools tools, FunctionInvocationContext context, CancellationToken ct)
    {
        if (context.CallContent.Exception is not null)
        {
            return "Refused: the arguments are not valid JSON. Send them again.";
        }

        object? answer;
        try
        {
            answer = await context.Function.InvokeAsync(context.Arguments, ct);
        }
        catch (Exception e) when (e is ArgumentException or JsonException)
        {
            // The AI wrote the arguments, so it can correct them.
            return $"Refused: the arguments do not fit the tool. {e.Message}";
        }

        // Nobody needs another answer, and it would cost money.
        context.Terminate = tools.IsOver;
        return answer;
    }

    private static IEnumerable<AITool> Describe(DesignerTools tools)
    {
        yield return AIFunctionFactory.Create((CancellationToken ct) => tools.ReadDesignAsync(ct), "read_design", "The look, the pages and the events of the draft as they are now.");
        yield return AIFunctionFactory.Create(
            ([Description("theme, pages or events")] string section, [Description("For pages: the kinds of blocks to explain in full, such as hero.")] string[]? blocks = null, CancellationToken ct = default) =>
                tools.ReadSchemaAsync(section, blocks, ct), "read_schema", "Explains what a section can contain.");
        yield return AIFunctionFactory.Create((CancellationToken ct) => tools.ListPicturesAsync(ct), "list_pictures", "The pictures of the shop, newest first. Use their IDs.");
        yield return AIFunctionFactory.Create(
            ([Description("An https address of a JPEG, PNG, WebP or GIF of at most 1 MB. It has to be in the wish.")] string address, [Description("What it shows, for people who cannot see it.")] string description, CancellationToken ct) =>
                tools.AddPictureAsync(address, description, ct), "add_picture", "Adds a picture from an address that the person wrote.");
        yield return AIFunctionFactory.Create((int revision, List<ItemEdit> edits, CancellationToken ct) => tools.EditAsync(revision, edits, ct), "edit_design",
            "Changes parts of the draft, with many edits in one call. Answers with the new revision, which the next call needs, and the problems that you have to fix.");
        yield return AIFunctionFactory.Create((string reason, CancellationToken ct) => tools.DeclineAsync(reason, ct), "decline",
            "Says no to a wish that is not about the design of this web shop. Call it at once, before any other tool.");
        yield return AIFunctionFactory.Create((string answer, CancellationToken ct) => tools.FinishAsync(answer, ct), "finish", "Tells the person what you changed. Call it once, at the end.");
    }

    private IChatClient Connect(DesignerSetup setup) => setup.Dialect == AiDialect.Claude ? Claude(setup).AsIChatClient(setup.Model, defaultMaxOutputTokens: MostTokens) : OpenAi(setup);

    /// <summary>
    /// The address and the key are set here, so no variable of the server sends the key of the shop elsewhere. The SDK does not
    /// try again by itself: after a request that took too long, the provider would send the bill twice.
    /// </summary>
    private AnthropicClient Claude(DesignerSetup setup) => new()
    {
        ApiKey = setup.Key, AuthToken = null, BaseUrl = setup.Address.ToString().TrimEnd('/'), HttpClient = http.CreateClient(Known), MaxRetries = 0, Timeout = MostTimePerAnswer,
    };

    private ChatCompletionsClient OpenAi(DesignerSetup setup) => new(http.CreateClient(setup.IsLocal ? Local : setup.IsTyped ? PublicOnly : Known), setup.Address, setup.Key, setup.Model,
        setup.IsTyped ? [setup.LimitField, "max_tokens", ""] : [setup.LimitField]);

    public async Task<Result<IReadOnlyList<string>>> GetModelsAsync(DesignerSetup setup, CancellationToken ct)
    {
        IReadOnlyList<string> models = [];
        var asked = await GuardAsync(setup, async () =>
        {
            using var patience = CancellationTokenSource.CreateLinkedTokenSource(ct);
            patience.CancelAfter(TimeSpan.FromSeconds(20));
            models = setup.Dialect == AiDialect.Claude ? [.. (await Claude(setup).Models.List(cancellationToken: patience.Token)).Items.Select(m => m.ID)] : await OpenAi(setup).GetModelsAsync(patience.Token);
        }, ct);
        return asked.IsSuccess ? Result.From<IReadOnlyList<string>>([.. models.Where(m => m.Length is > 0 and <= 100).Distinct().Order(StringComparer.Ordinal).Take(500)]) : asked.Error;
    }

    /// <summary>The words of a provider can repeat parts of the key or of a request, so people only read ours.</summary>
    private async Task<Result> GuardAsync(DesignerSetup setup, Func<Task> work, CancellationToken ct)
    {
        try
        {
            await work();
            return Result.Success;
        }
        catch (DesignerRefusedException e)
        {
            return e.Error;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Whoever ended it knows why.
            return DesignerErrors.NoAnswer;
        }
        catch (Exception e)
        {
            var status = StatusOf(e);
            LogRefused((int)status, e.GetType().Name);
            return status switch
            {
                HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => DesignerErrors.BadKey,
                HttpStatusCode.NotFound => setup.IsTyped ? DesignerErrors.BadAddress : DesignerErrors.BadModel,
                HttpStatusCode.PaymentRequired or HttpStatusCode.TooManyRequests => DesignerErrors.NoMoney,
                _ => DesignerErrors.NoAnswer,
            };
        }
    }

    public static HttpStatusCode StatusOf(Exception e) => e switch
    {
        AnthropicApiException a => a.StatusCode,
        ProviderException p => p.Status,
        _ => default,
    };

    [LoggerMessage(LogLevel.Warning, "The AI provider refused with status {Status} ({Kind})")]
    private partial void LogRefused(int status, string kind);
}
