namespace AnyShop.Modules.Identity.Application.Security;

/// <param name="WaitsUntil">When the change takes effect, or null if it already has.</param>
public sealed record ChangeOutcome(DateTimeOffset? WaitsUntil)
{
    public static readonly ChangeOutcome Applied = new(WaitsUntil: null);

    public bool IsApplied => WaitsUntil is null;
}
