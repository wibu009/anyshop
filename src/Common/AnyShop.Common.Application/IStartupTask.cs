namespace AnyShop.Common.Application;

/// <summary>Something a module checks or creates when the application starts. Must be safe to repeat.</summary>
public interface IStartupTask
{
    Task RunAsync(CancellationToken ct);
}
