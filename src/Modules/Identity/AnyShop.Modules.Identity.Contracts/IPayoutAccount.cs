namespace AnyShop.Modules.Identity.Contracts;

/// <summary>
/// Where customers send their money. A thief would change it first, so it belongs to the security settings: a change
/// needs a passkey, waits 24 hours and is reported to the owner.
/// </summary>
public interface IPayoutAccount
{
    /// <summary>Null if the shop does not take bank transfers yet.</summary>
    Task<PayoutAccount?> GetAsync(CancellationToken ct);
}

/// <param name="BankCode">The six digits that VietQR uses for the bank. Empty outside Vietnam.</param>
public sealed record PayoutAccount(string BankName, string? BankCode, string AccountNumber, string Holder);
