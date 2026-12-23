namespace AnyShop.Modules.Orders.Domain.Returns;

public enum ReturnCondition
{
    Resellable,

    /// <summary>The customer gets the money, but the goods do not go back to available stock (rule 7.2).</summary>
    Damaged,
}
