using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Identity.Domain.Roles;

/// <summary>What staff may do. The owner defines the roles; the owner's own account has none.</summary>
public sealed class Role
{
    private Role()
    {
    }

    public Guid Id { get; private set; }
    public string Name { get; private set; } = null!;

    /// <summary>Names of permissions. The domain does not need to know what they mean.</summary>
    public IReadOnlyList<string> Permissions { get; private set; } = [];

    /// <summary>The largest discount on one sale, in percent.</summary>
    public decimal MaxDiscountPercent { get; private set; }

    /// <summary>The most cash to pay back for one return, or empty without a limit.</summary>
    public decimal? MaxRefund { get; private set; }

    /// <summary>Whoever has this role needs a passkey or an authenticator app before doing anything else.</summary>
    public bool NeedsSecondStep { get; private set; }

    public static Result<Role> Create(string? name, IReadOnlyList<string>? permissions, decimal? maxDiscountPercent, decimal? maxRefund, bool needsSecondStep, Currency currency)
    {
        var role = new Role { Id = Guid.CreateVersion7() };
        var changed = role.Change(name, permissions, maxDiscountPercent, maxRefund, needsSecondStep, currency);
        return changed.IsSuccess ? role : changed.Error;
    }

    public Result Change(string? name, IReadOnlyList<string>? permissions, decimal? maxDiscountPercent, decimal? maxRefund, bool needsSecondStep, Currency currency)
    {
        var checks = new InputChecks();
        var newName = checks.Text(name, "name", "Name", 100);
        var chosen = checks.Items(permissions, "permissions");
        Percentage.Check(checks, maxDiscountPercent, "maxDiscountPercent", "The largest discount");
        if (maxRefund is not null)
        {
            currency.CheckUnitAmount(checks, maxRefund, "maxRefund", "The largest refund");
        }

        if (checks.Error is { } error)
        {
            return error;
        }

        (Name, Permissions, MaxDiscountPercent, MaxRefund, NeedsSecondStep) =
            (newName, [.. chosen.Distinct().Order(StringComparer.Ordinal)], maxDiscountPercent!.Value, maxRefund, needsSecondStep);
        return Result.Success;
    }
}
