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
/// <param name="limitFields">
/// How this provider calls the longest answer. If it is unknown, all names to try: a provider that refuses a request did
/// nothing yet. An empty name sends no limit.
/// </param>
internal sealed class ChatCompletionsClient(HttpClient http, Uri address, string key, string model, params string[] limitFields) : IChatClient
{
    private int _limitField;

    /// <summary>A careful guess. English has about four, other languages fewer.</summary>
    private const int CharactersPerToken = 2;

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

        JsonNode answer;
        while (true)
        {
            if (options?.MaxOutputTokens is { } most && limitFields[_limitField].Length > 0)
            {
                body[limitFields[_limitField]] = most;
            }

            try
            {
                answer = await SendAsync(HttpMethod.Post, "chat/completions", body, cancellationToken);
                break;
            }
            catch (ProviderException e) when (e.Status == HttpStatusCode.BadRequest && _limitField < limitFields.Length - 1)
            {
                body.Remove(limitFields[_limitField++]);
            }
        }

        if (answer["choices"] is not JsonArray { Count: > 0 } choices || choices[0]?["message"] is not JsonObject said)
        {
            throw new ProviderException(HttpStatusCode.BadGateway);
        }

        return new ChatResponse(Read(said))
        {
            FinishReason = choices[0]!["finish_reason"]?.ToString() switch { "length" => ChatFinishReason.Length, "tool_calls" => ChatFinishReason.ToolCalls, _ => ChatFinishReason.Stop },
            Usage = new UsageDetails { TotalTokenCount = CountTokens(answer["usage"] as JsonObject) ?? (body.ToJsonString().Length + said.ToJsonString().Length) / CharactersPerToken },
        };
    }

    /// <returns>Null if the provider does not say it. Then the caller has to guess, because without a number a wish has no limit.</returns>
    private static long? CountTokens(JsonObject? usage)
    {
        var total = Math.Max(Read("total_tokens"), Read("prompt_tokens") + Read("completion_tokens"));
        return total > 0 ? total : null;

        long Read(string field) => usage?[field] is JsonValue value && value.TryGetValue<int>(out var number) ? Math.Max(number, 0) : 0;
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
            var content = FunctionCallContent.CreateFromParsedArguments(call["function"]?["arguments"]?.ToString() ?? "{}", call["id"]?.ToString() ?? "", call["function"]?["name"]?.ToString() ?? "",
                arguments => JsonSerializer.Deserialize<Dictionary<string, object?>>(arguments));
            if (content.Exception is not null && call["function"] is JsonObject function)
            {
                // The AI hears about its mistake, and the provider would refuse to read it again.
                function["arguments"] = "{}";
            }

            message.Contents.Add(content);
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
