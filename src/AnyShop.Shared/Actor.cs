using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Shared;

public enum ActorType
{
    Human,
    AiAgent,
    Integration,
    System,
}

/// <summary>Who did something, and for whom if they acted for another person (rule 10.6).</summary>
public sealed record Actor(ActorType Type, Guid Id, Guid? OnBehalfOfId);

public interface ICurrentActor
{
    Actor Get();
}

public static class ActorMapping
{
    public static void HasActor<T>(this EntityTypeBuilder<T> builder, Expression<Func<T, Actor>> property)
        where T : class =>
        builder.ComplexProperty(property!, actor =>
        {
            actor.Property(a => a.Type).HasColumnName("actor_type").HasConversion<string>().HasMaxLength(20);
            actor.Property(a => a.Id).HasColumnName("actor_id");
            actor.Property(a => a.OnBehalfOfId).HasColumnName("actor_on_behalf_of_id");
        });
}
