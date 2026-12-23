namespace AnyShop.Modules.Identity.Contracts;

public static class AccessPolicies
{
    /// <summary>
    /// The authentication scheme for the access key of an AI assistant. Only endpoints that ask for it accept the
    /// key, and those endpoints accept nothing else.
    /// </summary>
    public const string AiAssistantScheme = "AiAssistantKey";
}
