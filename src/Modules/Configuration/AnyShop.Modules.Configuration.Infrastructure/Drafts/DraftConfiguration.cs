using System.Text.Json;
using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Configuration.Domain;
using AnyShop.Modules.Configuration.Domain.Drafts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Modules.Configuration.Infrastructure.Drafts;

internal sealed class DraftConfiguration : IEntityTypeConfiguration<Draft>
{
    public void Configure(EntityTypeBuilder<Draft> builder)
    {
        builder.ToTable("configuration_drafts");
        builder.Property(d => d.Id).ValueGeneratedNever();
        builder.Property(d => d.Title).HasMaxLength(200);
        builder.Property(d => d.Status).HasConversion<string>().HasMaxLength(20);
        builder.HasActor(d => d.CreatedBy);
        builder.HasActor(d => d.UpdatedBy, "updated_by");
        builder.Property(d => d.Changes).HasColumnType("jsonb").HasConversion(
            v => JsonSerializer.Serialize(v, JsonSerializerOptions.Web),
            v => JsonSerializer.Deserialize<List<ConfigurationChange>>(v, JsonSerializerOptions.Web)!,
            new ValueComparer<IReadOnlyList<ConfigurationChange>>((a, b) => ReferenceEquals(a, b), v => v.Count, v => v));
    }
}
