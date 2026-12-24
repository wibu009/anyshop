namespace AnyShop.Modules.Identity.Contracts;

public static class AccessPolicies
{
    /// <summary>
    /// The authentication scheme for the access key of an AI assistant. Only endpoints that ask for it accept the
    /// key, and those endpoints accept nothing else.
    /// </summary>
    public const string AiAssistantScheme = "AiAssistantKey";

    /// <summary>The same for the key of an AI worker. It opens only the endpoints of its job.</summary>
    public const string AiWorkerScheme = "AiWorkerKey";

    /// <summary>The policy of those endpoints.</summary>
    public const string AiWorker = "ai-worker";
}
