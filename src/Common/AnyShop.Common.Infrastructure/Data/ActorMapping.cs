using System.Linq.Expressions;
using AnyShop.Common.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Common.Infrastructure.Data;

public static class ActorMapping
{
    public static void HasActor<T>(this EntityTypeBuilder<T> builder, Expression<Func<T, Actor>> property)
        where T : class =>
        builder.ComplexProperty(property!, actor =>
        {
            actor.Ignore(a => a.IsHuman);
            actor.Property(a => a.Type).HasColumnName("actor_type").HasConversion<string>().HasMaxLength(20);
            actor.Property(a => a.Id).HasColumnName("actor_id");
            actor.Property(a => a.OnBehalfOfId).HasColumnName("actor_on_behalf_of_id");
        });
}
