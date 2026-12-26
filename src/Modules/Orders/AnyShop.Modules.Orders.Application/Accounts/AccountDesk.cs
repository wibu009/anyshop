using AnyShop.Modules.Configuration.Contracts;
using System.Security.Cryptography;
using System.Text;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Orders.Domain.Accounts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Accounts;

/// <summary>What the browser of a customer remembers. It has nothing to do with the sign-in of the staff.</summary>
public interface IVisitorCookie
{
    string? Secret { get; }

    /// <summary>The network that asks, for limits.</summary>
    string Network { get; }
    void Write(string secret, TimeSpan lifetime);
    void Forget();
}

/// <summary>The customer that AI agents use in local development.</summary>
/// <param name="Code">Works instead of a message. Empty if these accounts are off, and then the customer cannot do anything.</param>
public sealed record SampleCustomer(string Email, string? Code);

/// <summary>Whose account the current request belongs to.</summary>
internal sealed class AccountDesk(IVisitorCookie cookie, IShopAccountRepository accounts, IReadDb db, IUnitOfWork unitOfWork, ISettings settings, SampleCustomer sample, TimeProvider clock)
{
    public async Task<Guid?> FindIdAsync(CancellationToken ct)
    {
        // While the owner has turned accounts off, nobody has one, whatever their browser says.
        if (cookie.Secret is not { Length: > 20 and < 200 } secret || !await settings.GetAsync(ShopFormat.UsesAccounts, ct))
        {
            return null;
        }

        var (hash, now, closed) = (Hash(secret), clock.GetUtcNow(), sample.Code is null ? sample.Email : null);
        return await db.Query<ShopAccountSession>().Where(s => s.SecretHash == hash && s.EndsAt > now && db.Query<ShopAccount>().Any(a => a.Id == s.AccountId && a.Email != closed)).Select(s => (Guid?)s.AccountId).SingleOrDefaultAsync(ct);
    }

    /// <summary>Changes the own account in a transaction, one change after another. Refused if nobody is signed in.</summary>
    public async Task<Result<T>> ChangeAsync<T>(Func<ShopAccount, Task<Result<T>>> change, CancellationToken ct) => await FindIdAsync(ct) is not { } id ? AccountErrors.SignedOut
        : await unitOfWork.InTransactionAsync<T>($"shop-account:{id}", async () =>
        {
            if (await accounts.LockAsync(id, ct) is not { } account)
            {
                return AccountErrors.SignedOut;
            }

            var changed = await change(account);
            if (changed.IsSuccess)
            {
                await unitOfWork.SaveChangesAsync(ct);
            }

            return changed;
        }, ct);

    /// <summary>For an order that is saved now. Nobody deletes the account before that. The caller is in a transaction.</summary>
    public async Task<Guid?> KeepAsync(CancellationToken ct) => await FindIdAsync(ct) is { } id && await accounts.LockAsync(id, ct) is not null ? id : null;

    /// <summary>The person whom the counter knows, if somebody of the shop has connected them.</summary>
    public async Task<Guid?> FindCustomerIdAsync(CancellationToken ct) =>
        await FindIdAsync(ct) is { } id ? await db.Query<ShopAccount>().Where(a => a.Id == id).Select(a => a.CustomerId).SingleOrDefaultAsync(ct) : null;

    public static string Hash(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    public static string NewSecret() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
}

internal static class AccountErrors
{
    public static readonly Error Off = Error.Conflict("accounts_off", "This shop has no accounts for customers.");

    public static readonly Error SignedOut = Error.Conflict("signed_out", "You are not signed in any more. Sign in again.");

    public static readonly Error WrongCode = Error.InvalidField("code", "This code is wrong or too old. Look at the newest message, or ask for another one.");

    public static readonly Error TooManyCodes = Error.Conflict("too_many_codes", "Several codes went to this address already. Look into your mailbox, also at the unwanted messages, or try again in an hour.");

    public static readonly Error TooManyTries = Error.Conflict("too_many_tries", "Too many tries. Wait ten minutes, and ask for a new code.");

    public static readonly Error MailAway = Error.Conflict("mail_away", "The shop cannot send emails at the moment. You can order without an account.");

    public static readonly Error TooManyAddresses = Error.Conflict("too_many_addresses", "You can save ten addresses. Remove one that you do not need.");

    public static readonly Error TooManyWishes = Error.Conflict("too_many_wishes", "The wish list has room for 200 products. Remove some first.");

    public static readonly Error HasOther = Error.Conflict("has_other_account", "This customer has another account already. Disconnect that one first.");

    public static readonly Error OrderNotYours = Error.NotFound("This order does not belong to your account.");

    public static readonly Error OrderTaken = Error.Conflict("order_taken", "This order belongs to another account already.");

    public static readonly Error CardWrong = Error.InvalidField("code", "This code is wrong or too old. The customer can make a new one on the page \"My account\".");

    public static readonly Error AlreadyConnected = Error.Conflict("already_connected", "This account belongs to another customer already. Disconnect it there first.");
}
