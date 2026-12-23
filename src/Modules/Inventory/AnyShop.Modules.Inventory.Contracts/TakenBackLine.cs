namespace AnyShop.Modules.Inventory.Contracts;

/// <param name="IsResellable">Damaged goods do not go back to available stock (rule 7.2).</param>
/// <param name="IsLost">It never came back.</param>
public sealed record TakenBackLine(StockLine Line, bool IsResellable, bool IsLost = false);
