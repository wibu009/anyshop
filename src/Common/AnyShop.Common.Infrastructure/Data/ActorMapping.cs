using System.Linq.Expressions;
using AnyShop.Common.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Common.Infrastructure.Data;

public static class ActorMapping
{
    public static void HasActor<T>(this EntityTypeBuilder<T> builder, Expression<Func<T, Actor>> property, string prefix = "actor")
        where T : class =>
        builder.ComplexProperty(property!, actor =>
        {
            actor.Ignore(a => a.IsHuman);
            actor.Property(a => a.Type).HasColumnName($"{prefix}_type").HasConversion<string>().HasMaxLength(20);
            actor.Property(a => a.Id).HasColumnName($"{prefix}_id");
            actor.Property(a => a.OnBehalfOfId).HasColumnName($"{prefix}_on_behalf_of_id");
        });
}
