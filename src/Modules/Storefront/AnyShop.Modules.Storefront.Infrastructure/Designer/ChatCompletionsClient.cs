using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.AI;

namespace AnyShop.Modules.Storefront.Infrastructure.Designer;

/// <summary>
/// Speaks the language of OpenAI, which most providers understand. An answer goes back exactly as it came: Gemini, DeepSeek
/// and Kimi put their thoughts next to a tool call and refuse the conversation if somebody drops them.
/// </summary>
/// <param name="sendsLimit">Whether to send how long an answer may be. Only OpenAI knows the name of that field for sure.</param>
internal sealed class ChatCompletionsClient(HttpClient http, Uri address, string key, string model, bool sendsLimit) : IChatClient
{
    public async Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        var body = new JsonObject { ["model"] = model, ["messages"] = new JsonArray([.. messages.SelectMany(Write)]) };
        if (options?.Tools is { Count: > 0 } tools)
        {
            body["tools"] = new JsonArray([.. tools.OfType<AIFunctionDeclaration>().Select(t => new JsonObject
            {
                ["type"] = "function",
                ["function"] = new JsonObject { ["name"] = t.Name, ["description"] = t.Description, ["parameters"] = JsonNode.Parse(t.JsonSchema.GetRawText()) },
            })]);
        }

        if (sendsLimit && options?.MaxOutputTokens is { } most)
        {
            body["max_completion_tokens"] = most;
        }

        var answer = await SendAsync(HttpMethod.Post, "chat/completions", body, cancellationToken);
        if (answer["choices"] is not JsonArray { Count: > 0 } choices || choices[0]?["message"] is not JsonObject said)
        {
            throw new ProviderException(HttpStatusCode.BadGateway);
        }

        return new ChatResponse(Read(said))
        {
            FinishReason = choices[0]!["finish_reason"]?.ToString() switch { "length" => ChatFinishReason.Length, "tool_calls" => ChatFinishReason.ToolCalls, _ => ChatFinishReason.Stop },
            Usage = answer["usage"] is JsonObject usage ? new UsageDetails { TotalTokenCount = (long?)(usage["total_tokens"] as JsonValue)?.GetValue<decimal>() } : null,
        };
    }

    /// <summary>The models that this key can use.</summary>
    public async Task<IReadOnlyList<string>> GetModelsAsync(CancellationToken ct) =>
    [
        .. ((await SendAsync(HttpMethod.Get, "models", null, ct))["data"] as JsonArray ?? []).Select(m => m?["id"]?.ToString()).OfType<string>()
            // Gemini writes "models/" before its names, and takes them without it.
            .Select(id => id.StartsWith("models/", StringComparison.Ordinal) ? id["models/".Length..] : id),
    ];

    private async Task<JsonNode> SendAsync(HttpMethod method, string path, JsonObject? body, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(method, new Uri(address.ToString().TrimEnd('/') + '/' + path));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
        request.Content = body is null ? null : JsonContent.Create(body);
        using var response = await http.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
        {
            throw new ProviderException(response.StatusCode);
        }

        try
        {
            return await response.Content.ReadFromJsonAsync<JsonNode>(ct) ?? throw new ProviderException(HttpStatusCode.BadGateway);
        }
        catch (JsonException)
        {
            throw new ProviderException(HttpStatusCode.BadGateway);
        }
    }

    private static IEnumerable<JsonNode> Write(ChatMessage message)
    {
        if (message.RawRepresentation is JsonObject said)
        {
            // Empty fields say nothing, and not every provider takes back all that it sends.
            yield return new JsonObject(said.Where(f => f.Value is not (null or JsonArray { Count: 0 })).Select(f => KeyValuePair.Create(f.Key, (JsonNode?)f.Value!.DeepClone())));
            yield break;
        }

        foreach (var result in message.Contents.OfType<FunctionResultContent>())
        {
            yield return new JsonObject { ["role"] = "tool", ["tool_call_id"] = result.CallId, ["content"] = result.Result?.ToString() ?? "" };
        }

        if (message.Text.Length > 0)
        {
            yield return new JsonObject { ["role"] = message.Role.Value, ["content"] = message.Text };
        }
    }

    private static ChatMessage Read(JsonObject said)
    {
        var message = new ChatMessage(ChatRole.Assistant, (said["content"] as JsonValue)?.ToString()) { RawRepresentation = said };
        foreach (var call in (said["tool_calls"] as JsonArray ?? []).OfType<JsonObject>())
        {
            message.Contents.Add(FunctionCallContent.CreateFromParsedArguments(call["function"]?["arguments"]?.ToString() ?? "{}", call["id"]?.ToString() ?? "", call["function"]?["name"]?.ToString() ?? "",
                arguments => JsonSerializer.Deserialize<Dictionary<string, object?>>(arguments)));
        }

        return message;
    }

    public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public void Dispose()
    {
    }
}

/// <summary>Only the status: the words of a provider can repeat the key.</summary>
internal sealed class ProviderException(HttpStatusCode status) : Exception($"The provider answered {(int)status}.")
{
    public HttpStatusCode Status => status;
}
