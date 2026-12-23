using AnyShop.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Modules.Identity;

internal sealed class User
{
    public Guid Id { get; init; }
    public required string Email { get; init; }
    public required string PasswordHash { get; init; }
    public ActorType Type { get; init; }

    /// <summary>Has a public password, so it only works while SampleData:AiAgentAccounts is on.</summary>
    public bool IsSample { get; init; }

    public static string NormalizeEmail(string? email) => email?.Trim().ToLowerInvariant() ?? "";
}

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("users");
        builder.Property(u => u.Id).ValueGeneratedNever();
        builder.Property(u => u.Email).HasMaxLength(254);
        builder.HasIndex(u => u.Email).IsUnique();
        builder.Property(u => u.PasswordHash).HasMaxLength(200);
        builder.Property(u => u.Type).HasConversion<string>().HasMaxLength(20);
    }
}
