using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Orders.Domain.Pricing;

namespace AnyShop.Modules.Orders.Domain.Rules;

/// <summary>What a rule may know about a line of a sale.</summary>
/// <param name="IsDivided">It is sold by weight, length or volume. Then the whole line counts as one piece, and nobody gets it for free (rule 2.8).</param>
public sealed record RuleLine(string Kind, Guid ProductId, decimal Quantity, decimal UnitPrice, bool IsDivided = false)
{
    public decimal Pieces => IsDivided ? 1 : Quantity;
}

/// <summary>When and where a sale happens, on the clock and in the calendar of the shop.</summary>
/// <param name="Day">The business day (rule 10.5).</param>
/// <param name="Date">What a calendar on the wall shows. It can be the day after the business day.</param>
public sealed record RuleMoment(RulePlace Place, DateOnly Day, DateOnly Date, TimeOnly Time);

/// <param name="Amount">How much cheaper it made the sale. 0 for a rule that does something else.</param>
public sealed record AppliedRule(ShopRule Rule, decimal Amount);

/// <param name="Discounts">For each line, in the same order.</param>
/// <param name="Applied">What did something, in the order of the shop.</param>
public sealed record RuleOutcome(IReadOnlyList<decimal> Discounts, IReadOnlyList<AppliedRule> Applied)
{
    /// <summary>Why the code of the customer does nothing.</summary>
    public Error? CouponProblem { get; init; }

    /// <summary>The rule of the code, if it did something.</summary>
    public ShopRule? Coupon => Applied.FirstOrDefault(a => a.Rule.Coupon is not null)?.Rule;

    public bool HasFreeDelivery => Applied.Any(a => a.Rule.Then.Do == RuleAction.FreeDelivery);

    public ShopRule? Refusal => Applied.FirstOrDefault(a => a.Rule.Then.Do == RuleAction.Refuse)?.Rule;

    /// <summary>For something that is allowed already: only what makes it cheaper, and what to say.</summary>
    public RuleOutcome WithoutQuestions() => this with { Applied = [.. Applied.Where(a => a.Rule.Then.Do is not (RuleAction.Refuse or RuleAction.Confirm))] };

    public IEnumerable<ShopRule> ToConfirm => Applied.Where(a => a.Rule.Then.Do == RuleAction.Confirm).Select(a => a.Rule);
}

/// <summary>
/// The only place on the server that applies the rules of the shop. <c>web/src/features/offline/rules.ts</c> does the same for
/// a till without a connection. Both are tested with tests/rules.json, so change them together.
/// </summary>
public static class RuleBook
{
    public static RuleOutcome Apply(IReadOnlyList<ShopRule> rules, IReadOnlyList<RuleLine> lines, RuleMoment moment, Currency currency)
    {
        var full = lines.Select(l => currency.Round(l.UnitPrice * l.Quantity)).ToList();
        var fitting = rules.OrderBy(r => r.Position).ThenBy(r => r.Key, StringComparer.Ordinal)
            .Where(r => Counts(r, moment) && r.If.All(c => IsTrue(c, lines, full))).ToList();

        // Discounts that go together are one offer, and each that stands alone is another. The customer gets the best one.
        var best = Combine(fitting.Where(r => r.Then.IsDiscount && !r.IsAlone));
        foreach (var alone in fitting.Where(r => r.Then.IsDiscount && r.IsAlone))
        {
            var other = Combine([alone]);
            best = other.Discounts.Sum() > best.Discounts.Sum() ? other : best;
        }

        var amounts = best.Applied.ToDictionary(a => a.Rule, a => a.Amount);
        return new RuleOutcome(best.Discounts,
            [.. fitting.Where(r => !r.Then.IsDiscount || amounts.ContainsKey(r)).Select(r => new AppliedRule(r, amounts.GetValueOrDefault(r)))]);

        RuleOutcome Combine(IEnumerable<ShopRule> together)
        {
            var taken = new decimal[lines.Count];
            var applied = new List<AppliedRule>();
            foreach (var rule in together)
            {
                var less = Discount(rule.Then, lines, [.. full.Select((amount, i) => amount - taken[i])], currency);
                if (less.Sum() > 0)
                {
                    applied.Add(new AppliedRule(rule, less.Sum()));
                    for (var i = 0; i < taken.Length; i++)
                    {
                        taken[i] += less[i];
                    }
                }
            }

            return new RuleOutcome(taken, applied);
        }
    }

    /// <summary>Whether this is the place and the time for the rule.</summary>
    public static bool Counts(ShopRule rule, RuleMoment moment)
    {
        var (after, before) = (rule.After ?? TimeOnly.MinValue, rule.Before);
        var isTime = before is null ? moment.Time >= after
            : after <= before ? moment.Time >= after && moment.Time < before : moment.Time >= after || moment.Time < before;
        // A night belongs to the day on which it began: Friday from 22:00 to 2:00 ends on Saturday.
        var day = before is null || after <= before ? moment.Day : moment.Time < before ? moment.Date.AddDays(-1) : moment.Date;
        return isTime && (rule.Where == RulePlace.Everywhere || rule.Where == moment.Place) && day >= (rule.From ?? DateOnly.MinValue)
            && day <= (rule.To ?? DateOnly.MaxValue) && (rule.Days.Count == 0 || rule.Days.Contains(day.DayOfWeek));
    }

    private static bool IsTrue(RuleCondition condition, IReadOnlyList<RuleLine> lines, IReadOnlyList<decimal> full)
    {
        var those = lines.Index().Where(l => condition.Of.Has(l.Item)).ToList();
        var value = condition.What switch
        {
            RuleFact.Amount => those.Sum(l => full[l.Index]),
            RuleFact.Pieces => those.Sum(l => l.Item.Pieces),
            _ => those.Select(l => l.Item.ProductId).Distinct().Count(),
        };
        return value >= (condition.AtLeast ?? 0) && value <= (condition.AtMost ?? decimal.MaxValue);
    }

    /// <param name="left">What is left to pay for each line.</param>
    private static decimal[] Discount(RuleEffect effect, IReadOnlyList<RuleLine> lines, decimal[] left, Currency currency)
    {
        var less = new decimal[lines.Count];
        var those = lines.Index().Where(l => effect.Of.Has(l.Item)).ToList();
        switch (effect.Do)
        {
            case RuleAction.Percent:
                foreach (var (i, _) in those)
                {
                    less[i] = currency.Round(left[i] * effect.Percent!.Value / 100);
                }

                break;
            case RuleAction.Amount:
                Spread(effect.Amount!.Value);
                break;
            case RuleAction.CheapestFree:
                those = those.FindAll(l => !l.Item.IsDivided);
                // Every so many pieces, whatever their prices are, so the order of the scans does not matter.
                var free = Math.Floor(those.Sum(l => l.Item.Quantity) / effect.Every!.Value);
                var saved = 0m;
                // An earlier rule can have made a piece cheaper already, so only what is left of it can be free.
                foreach (var (i, line) in those.Order(Comparer<(int Index, RuleLine Item)>.Create((a, b) =>
                    (left[a.Index] * b.Item.Quantity).CompareTo(left[b.Index] * a.Item.Quantity) is var order and not 0 ? order : a.Index.CompareTo(b.Index))))
                {
                    var pieces = Math.Min(free, Math.Floor(line.Quantity));
                    saved += Proration.UpTo(left[i], pieces, line.Quantity, currency);
                    free -= pieces;
                }

                Spread(saved);
                break;
        }

        return less;

        // Every piece gets its share. Otherwise somebody could bring back the paid ones and keep the free one (rule 1.5).
        void Spread(decimal amount)
        {
            var (whole, before) = (those.Sum(l => left[l.Index]), 0m);
            foreach (var (i, _) in those)
            {
                less[i] = Proration.Between(Math.Min(amount, whole), before, before + left[i], whole, currency);
                before += left[i];
            }
        }
    }
}
