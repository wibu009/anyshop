using System.Text.Json.Serialization;

namespace AnyShop.Modules.Storefront.Domain.Designer;

/// <summary>How a provider wants to be spoken to.</summary>
public enum AiDialect
{
    Claude,
    OpenAi,
}

/// <param name="Address">Null if the owner enters it.</param>
/// <param name="KeysPage">Where people make a key.</param>
/// <param name="Models">To begin with, the strongest first. They get old, so the owner can load the list of the provider and type any other.</param>
public sealed record AiProvider(string Key, string Name, AiDialect Dialect, string? Address, string? KeysPage, IReadOnlyList<AiModel> Models)
{
    /// <summary>How the field is called that limits the length of an answer. Most providers follow the new name.</summary>
    [JsonIgnore]
    public string LimitField { get; init; } = "max_completion_tokens";
    public bool NeedsKey { get; init; } = true;
}

public sealed record AiModel(string Id, string Name, string Fits);

/// <summary>The providers that need no address. All but Claude speak like OpenAI. Names and models are from their own documents, December 2026.</summary>
public static class AiProviders
{
    private const string Strong = "Strongest, costs most";
    private const string Balanced = "Good for most wishes";
    private const string Cheap = "Fast and cheap, for small changes";
    public const string Custom = "Compatible";
    public const string LocalKey = "Local";

    public static readonly IReadOnlyList<AiProvider> All =
    [
        new("Anthropic", "Claude (Anthropic)", AiDialect.Claude, "https://api.anthropic.com", "https://platform.claude.com/settings/keys",
            [new("claude-opus-5-6", "Claude Opus 5.6", Strong), new("claude-sonnet-5-6", "Claude Sonnet 5.6", Balanced), new("claude-haiku-5-5", "Claude Haiku 5.5", Cheap)]),
        new("OpenAi", "OpenAI", AiDialect.OpenAi, "https://api.openai.com/v1", "https://platform.openai.com/api-keys",
            [new("gpt-6.3-astra", "GPT-6.3 Astra", Strong), new("gpt-6.1-terra", "GPT-6.1 Terra", Balanced), new("gpt-6-luna", "GPT-6 Luna", Cheap)]),
        new("Gemini", "Gemini (Google)", AiDialect.OpenAi, "https://generativelanguage.googleapis.com/v1beta/openai", "https://aistudio.google.com/apikey",
            [new("gemini-3.8-flash", "Gemini 3.8 Flash", Balanced), new("gemini-3.5-flash-lite", "Gemini 3.5 Flash-Lite", Cheap)]),
        new("DeepSeek", "DeepSeek", AiDialect.OpenAi, "https://api.deepseek.com", "https://platform.deepseek.com/api_keys",
            [new("deepseek-v4-pro", "DeepSeek V4 Pro", Strong), new("deepseek-flash", "DeepSeek Flash", Cheap)]) { LimitField = "max_tokens" },
        new("Qwen", "Qwen (Alibaba)", AiDialect.OpenAi, "https://dashscope-intl.aliyuncs.com/compatible-mode/v1", "https://modelstudio.console.alibabacloud.com",
            [new("qwen4-max", "Qwen4 Max", Strong), new("qwen3.7-plus", "Qwen3.7 Plus", Balanced), new("qwen3.8-flash", "Qwen3.8 Flash", Cheap)]),
        new("Kimi", "Kimi (Moonshot AI)", AiDialect.OpenAi, "https://api.moonshot.ai/v1", "https://platform.kimi.ai", [new("kimi-k3.1-pro", "Kimi K3.1 Pro", Strong)]),
        new("Glm", "GLM (Z.ai)", AiDialect.OpenAi, "https://api.z.ai/api/paas/v4", "https://z.ai/model-api", [new("glm-5.4", "GLM-5.4", Strong), new("glm-5.3-flash", "GLM-5.3 Flash", Cheap)])
            { LimitField = "max_tokens" },
        new("MiniMax", "MiniMax", AiDialect.OpenAi, "https://api.minimax.io/v1", "https://platform.minimax.io", [new("MiniMax-M3", "MiniMax M3", Strong)]),
        new(Custom, "Another one that works like OpenAI", AiDialect.OpenAi, null, null, []),
    ];

    /// <summary>A program such as Ollama or LM Studio on a computer of the shop. Its models are those that somebody loaded there.</summary>
    public static AiProvider Local(Uri address) => new(LocalKey, "Local AI (Ollama, LM Studio …)", AiDialect.OpenAi, address.ToString(), null, []) { LimitField = "max_tokens", NeedsKey = false };
}
