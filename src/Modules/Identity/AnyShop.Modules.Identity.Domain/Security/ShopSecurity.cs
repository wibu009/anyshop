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

    /// <summary>The bank account that customers pay to. All parts are empty if there is none.</summary>
    public string? PayoutBankName { get; private set; }
    public string? PayoutBankCode { get; private set; }
    public string? PayoutAccountNumber { get; private set; }
    public string? PayoutHolder { get; private set; }

    /// <summary>Since when refunds and settings wait, because somebody may have broken in. Empty while all is well.</summary>
    public DateTimeOffset? StoppedAt { get; private set; }

    public void Stop(DateTimeOffset now) => StoppedAt ??= now;

    public void Resume() => StoppedAt = null;

    public static ShopSecurity Default() => new() { Id = OnlyId };

    public void ChangeDailyRefundLimit(decimal? limit) => DailyRefundLimit = limit;

    public void ChangePayoutAccount(string? bankName, string? bankCode, string? accountNumber, string? holder) =>
        (PayoutBankName, PayoutBankCode, PayoutAccountNumber, PayoutHolder) = (bankName, bankCode, accountNumber, holder);

    public void ChangeNotificationEmail(string email) => NotificationEmail = email;
}
