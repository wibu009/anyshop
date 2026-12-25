namespace AnyShop.Modules.Identity.Domain.Security;

/// <summary>Changes that a thief would want. After the first sale they all wait (docs/SECURITY.md).</summary>
public enum ChangeKind
{
    DailyRefundLimit,
    NotificationEmail,
    OwnerPassword,
    OwnerPasskeyAdded,
    LastOwnerPasskeyRemoved,
    OwnerAuthenticatorAdded,
    OwnerAuthenticatorRemoved,
    PayoutAccount,

    /// <summary>The keys of a payment gateway. The payments module applies it.</summary>
    PaymentGateway,
}
