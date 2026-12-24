using System.Security.Cryptography;
using System.Text;
using AnyShop.Common.Application.Data;

namespace AnyShop.Modules.Orders.Application.Online;

/// <summary>
/// Order numbers follow each other, so someone who knows a phone number could try them all. The limit for an address
/// does not stop many addresses, so there is one for every phone number as well.
/// </summary>
internal sealed class PhoneGuesses(ITemporaryNotes notes)
{
    private const int MaxTries = 10;
    private static readonly TimeSpan Window = TimeSpan.FromHours(1);

    /// <summary>The hash only makes every number equally long. It can be guessed, so backups leave these notes out.</summary>
    public Task<bool> MayTryAsync(string phone, CancellationToken ct) =>
        notes.MayTryAsync("find-order", Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(phone))), MaxTries, Window, ct);
}
