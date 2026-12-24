using System.Text.Encodings.Web;
using System.Text.Json;
using AnyShop.Common.Domain.Results;
using ModelContextProtocol.Protocol;

namespace AnyShop.Common.Presentation.Mcp;

/// <summary>What the tools for AI assistants answer.</summary>
public static class ToolAnswer
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static CallToolResult From<T>(Result<T> result, Func<T, object> show) =>
        result.IsSuccess ? Text(JsonSerializer.Serialize(show(result.Value), Json)) : Refuse(result.Error);

    /// <summary>The message reaches the AI as a tool error, so it can correct itself.</summary>
    public static CallToolResult Refuse(Error error)
    {
        var refused = Text(string.Join(" ", [error.Message, .. error.Fields.Select(f => $"[{f.Key}]")]));
        refused.IsError = true;
        return refused;
    }

    private static CallToolResult Text(string text) => new() { Content = [new TextContentBlock { Text = text }] };
}
