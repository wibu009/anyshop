using System.Text.Json;
using System.Text.Json.Nodes;
using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Configuration.Domain;
using AnyShop.Modules.Configuration.Domain.Drafts;
using AnyShop.Modules.Configuration.Domain.Versions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Modules.Configuration.Infrastructure.Versions;

internal sealed class VersionConfiguration : IEntityTypeConfiguration<ConfigurationVersion>
{
    public void Configure(EntityTypeBuilder<ConfigurationVersion> builder)
    {
        builder.ToTable("configuration_versions");
        builder.HasKey(v => v.Number);
        builder.Property(v => v.Number).ValueGeneratedNever();
        builder.Property(v => v.Source).HasConversion<string>().HasMaxLength(20);
        builder.HasActor(v => v.PublishedBy);

        // A draft becomes at most one version.
        builder.HasOne<Draft>().WithOne().HasForeignKey<ConfigurationVersion>(v => v.DraftId).OnDelete(DeleteBehavior.Restrict);
        builder.Property(v => v.Snapshot).HasColumnType("jsonb").HasConversion(
            v => v.ToJson().ToJsonString(JsonSerializerOptions.Web),
            v => ConfigurationSnapshot.FromJson(JsonNode.Parse(v, null, default)!.AsObject()),
            new ValueComparer<ConfigurationSnapshot>((a, b) => ReferenceEquals(a, b), v => 0, v => v));
    }
}
