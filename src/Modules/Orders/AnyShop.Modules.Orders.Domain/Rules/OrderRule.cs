namespace AnyShop.Modules.Orders.Domain.Rules;

/// <summary>What an order keeps of a rule.</summary>
public sealed record RuleRecord(string Key, string Name, RuleAction Action, decimal Amount, string? Text, string? Code = null)
{
    public static RuleRecord Of(AppliedRule applied) => new(applied.Rule.Key, applied.Rule.Name, applied.Rule.Then.Do, applied.Amount, applied.Rule.Then.Text, applied.Rule.Coupon?.Code);
}

/// <summary>What a rule did to an order, copied like prices are. The rule can change or go away later.</summary>
public sealed class OrderRule
{
    private OrderRule()
    {
    }

    public Guid Id { get; private set; }
    public Guid OrderId { get; private set; }
    public int Position { get; private set; }

    /// <summary>The key of the rule in the configuration.</summary>
    public string Key { get; private set; } = null!;
    public string Name { get; private set; } = null!;
    public RuleAction Action { get; private set; }

    /// <summary>How much cheaper it made the order.</summary>
    public decimal Amount { get; private set; }

    /// <summary>What somebody confirmed or read.</summary>
    public string? Text { get; private set; }

    /// <summary>The code that the customer had.</summary>
    public string? Code { get; private set; }

    internal static OrderRule Create(int position, RuleRecord rule) => new()
    {
        Id = Guid.CreateVersion7(), Position = position, Key = rule.Key, Name = rule.Name, Action = rule.Action, Amount = rule.Amount, Text = rule.Text, Code = rule.Code,
    };
}
