namespace AnyShop.Modules.Inventory.Contracts;

/// <param name="IsResellable">Damaged goods do not go back to available stock (rule 7.2).</param>
public sealed record TakenBackLine(StockLine Line, bool IsResellable);
