using AnyShop.Modules.Configuration.Contracts;

namespace AnyShop.Modules.Configuration.Application.Features;

public static class AiAssistantFeature
{
    public const string Key = "ai-assistant";

    internal static readonly FeatureDefinition Definition = new(Key, "AI assistant",
        "Lets an AI assistant with its own key prepare configuration drafts through MCP. A person still approves and publishes.",
        EnabledByDefault: false);
}
