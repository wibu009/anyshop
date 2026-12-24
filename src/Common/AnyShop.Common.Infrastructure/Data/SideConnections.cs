using Microsoft.EntityFrameworkCore;

namespace AnyShop.Common.Infrastructure.Data;

/// <summary>
/// A few connections apart from those of the requests. A request that holds a connection and waits for a second one can
/// stop a server: if enough of them do it at once, everybody waits for everybody. What works beside a transaction takes
/// its connection from here, and never waits for one of the others.
/// </summary>
public sealed class SideConnections(Action<DbContextOptionsBuilder> configure, ModuleAssemblies mappings)
{
    private readonly DbContextOptions<AnyShopDbContext> _options = Build(configure);

    public AnyShopDbContext Open() => new(_options, mappings);

    private static DbContextOptions<AnyShopDbContext> Build(Action<DbContextOptionsBuilder> configure)
    {
        var options = new DbContextOptionsBuilder<AnyShopDbContext>();
        configure(options);
        return options.Options;
    }
}
