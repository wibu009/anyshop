using AnyShop.Common.Domain;

namespace AnyShop.Modules.Identity.Domain.Users;

public sealed class User
{
    private User()
    {
    }

    public Guid Id { get; private set; }
    public string Email { get; private set; } = null!;
    public string PasswordHash { get; private set; } = null!;
    public ActorType Type { get; private set; }

    /// <summary>Has a public password, so it only works while SampleData:AiAgentAccounts is on.</summary>
    public bool IsSample { get; private set; }

    public static User CreateOwner(string email, string passwordHash) =>
        Create(email, passwordHash, ActorType.Human, isSample: false);

    public static User CreateSampleAiAgent(string email, string passwordHash) =>
        Create(email, passwordHash, ActorType.AiAgent, isSample: true);

    public static string NormalizeEmail(string? email) => email?.Trim().ToLowerInvariant() ?? "";

    public Actor ToActor() => new(Type, Id, OnBehalfOfId: null);

    private static User Create(string email, string passwordHash, ActorType type, bool isSample) =>
        new()
        {
            Id = Guid.CreateVersion7(), Email = NormalizeEmail(email), PasswordHash = passwordHash, Type = type, IsSample = isSample,
        };
}
