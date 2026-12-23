namespace AnyShop.Modules.Identity.Domain.Security;

/// <summary>Security settings of the shop. There is one row. They change only through a pending change.</summary>
public sealed class ShopSecurity
{
    public const int OnlyId = 1;

    private ShopSecurity()
    {
    }

    public int Id { get; private set; }

    /// <summary>The most cash that all refunds of 24 hours may add up to, or empty without a limit.</summary>
    public decimal? DailyRefundLimit { get; private set; }

    /// <summary>Where security messages go. Empty for the email of the owner's account.</summary>
    public string? NotificationEmail { get; private set; }

    public static ShopSecurity Default() => new() { Id = OnlyId };

    public void ChangeDailyRefundLimit(decimal? limit) => DailyRefundLimit = limit;

    public void ChangeNotificationEmail(string email) => NotificationEmail = email;
}
