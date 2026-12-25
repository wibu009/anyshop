using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Orders.Domain.Tables;

namespace AnyShop.Modules.Orders.Application.Tables;

/// <summary>The checks that everything about codes on tables has in common.</summary>
internal sealed class TableDesk(ITableRepository tables, IInventory inventory, ISettings settings)
{
    /// <summary>Longer than anybody waits for a coffee. A phone shows its answer for as long.</summary>
    public static readonly TimeSpan Remembered = TimeSpan.FromHours(6);

    /// <summary>One request of a table after another, so many phones at once cannot fill the list of the counter.</summary>
    public static string LockOf(string code) => $"table-requests:{code.Replace("\0", "", StringComparison.Ordinal)}";

    public async Task<bool> IsOnAsync(CancellationToken ct) =>
        await settings.GetAsync(ShopFormat.UsesTableCodes, ct) && await settings.GetAsync(OrderSettings.UsesTabs, ct);

    /// <summary>For guests, who have no account.</summary>
    public async Task<Result<TableCode>> FindAsync(string? code, CancellationToken ct) =>
        code is { Length: > 0 and <= 32 } && !code.Contains('\0') && await IsOnAsync(ct) && await tables.FindAsync(code, ct) is { } table
            && !(await inventory.GetPlaceAsync(table.LocationId, ct)).IsClosed ? table : TableErrors.NotFound;
}
