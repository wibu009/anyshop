using System.Reflection;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Behaviors;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace AnyShop.Common.Application;

/// <summary>
/// Registers the handlers of a module and wraps them in the behaviors they need. The wrapping is decided
/// once at startup, so a request costs a few object creations and no reflection.
/// </summary>
public static class HandlerRegistration
{
    public static IServiceCollection AddHandlers(this IServiceCollection services, Assembly assembly)
    {
        foreach (var type in assembly.GetTypes().Where(t => t is { IsClass: true, IsAbstract: false, IsGenericTypeDefinition: false }))
        {
            foreach (var contract in type.GetInterfaces().Where(i => i.IsGenericType))
            {
                var definition = contract.GetGenericTypeDefinition();
                if (definition == typeof(ICommandHandler<,>))
                {
                    Register(nameof(AddCommandHandler), type, contract);
                }
                else if (definition == typeof(IQueryHandler<,>))
                {
                    Register(nameof(AddQueryHandler), type, contract);
                }
                else if (definition == typeof(IValidator<>))
                {
                    services.AddSingleton(contract, type);
                }
            }
        }

        return services;

        void Register(string method, Type handler, Type contract) =>
            typeof(HandlerRegistration).GetMethod(method, BindingFlags.NonPublic | BindingFlags.Static)!
                .MakeGenericMethod([handler, .. contract.GetGenericArguments()])
                .Invoke(null, [services]);
    }

    private static void AddCommandHandler<THandler, TCommand, TResponse>(IServiceCollection services)
        where THandler : class, ICommandHandler<TCommand, TResponse>
        where TCommand : ICommand<TResponse>
    {
        var isTransactional = typeof(TCommand).IsAssignableTo(typeof(ITransactionalCommand));
        services.AddScoped<THandler>();
        services.AddScoped<ICommandHandler<TCommand, TResponse>>(provider =>
        {
            ICommandHandler<TCommand, TResponse> handler = provider.GetRequiredService<THandler>();
            if (isTransactional)
            {
                handler = new TransactionBehavior<TCommand, TResponse>(handler, provider.GetRequiredService<IUnitOfWork>());
            }

            if (provider.GetService<IValidator<TCommand>>() is { } validator)
            {
                handler = new ValidationBehavior.Command<TCommand, TResponse>(handler, validator);
            }

            handler = new AccessBehavior.Command<TCommand, TResponse>(
                handler, provider.GetRequiredService<ICurrentAccess>(), provider.GetRequiredService<TimeProvider>());

            return new LoggingBehavior<TCommand, TResponse>(
                handler, provider.GetRequiredService<ILogger<LoggingBehavior<TCommand, TResponse>>>());
        });
    }

    private static void AddQueryHandler<THandler, TQuery, TResponse>(IServiceCollection services)
        where THandler : class, IQueryHandler<TQuery, TResponse>
        where TQuery : IQuery<TResponse>
    {
        services.AddScoped<THandler>();
        services.AddScoped<IQueryHandler<TQuery, TResponse>>(provider =>
        {
            IQueryHandler<TQuery, TResponse> handler = provider.GetRequiredService<THandler>();
            if (provider.GetService<IValidator<TQuery>>() is { } validator)
            {
                handler = new ValidationBehavior.Query<TQuery, TResponse>(handler, validator);
            }

            return new AccessBehavior.Query<TQuery, TResponse>(
                handler, provider.GetRequiredService<ICurrentAccess>(), provider.GetRequiredService<TimeProvider>());
        });
    }
}
