using AnyShop.Common.Application.Secrets;
using System.Globalization;
using System.Security.Cryptography;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Orders.Application.Online;
using AnyShop.Modules.Orders.Application.Online.Messages;
using AnyShop.Modules.Orders.Domain.Accounts;

namespace AnyShop.Modules.Orders.Application.Accounts;

/// <summary>
/// Sends a code to an email address. The answer is the same whether somebody has an account with it or not, so nobody learns who
/// buys here.
/// </summary>
/// <param name="IsVietnamese">The language of the page.</param>
[Public]
public sealed record AskForSignInCodeCommand(string? Email, bool IsVietnamese = false) : ICommand<string>;

/// <summary>Signs in with the code, and makes the account if there is none yet.</summary>
[Public]
public sealed record SignInWithCodeCommand(string? Email, string? Code) : ICommand<string>;

/// <param name="IsEverywhere">Also on all other devices, for example because one is lost.</param>
[Public]
public sealed record SignOutOfShopCommand(bool IsEverywhere = false) : ICommand<string>;

internal static class SignInCodes
{
    public const string Kind = "shop-sign-in";
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);

    /// <returns>In small letters. Empty if it is not an address.</returns>
    public static string ReadEmail(string? email, InputChecks checks)
    {
        var text = checks.Text(email, "email", "The email", 254).ToLowerInvariant();
        checks.That(ContactInput.IsPlainAddress(text), "email", "This is not an email address.");
        return text;
    }

    /// <summary>A hash of six digits is found out in a moment, so whoever reads the database must not find one. The key is not in there.</summary>
    public static string Hide(ISecretBox secrets, string email, string code) => secrets.IsReady ? secrets.Close(PurposeOf(email), code) : AccountDesk.Hash($"{email} {code}");

    public static bool IsRight(ISecretBox secrets, string email, string code, string? hidden) =>
        hidden is not null && (secrets.IsReady ? secrets.Open(PurposeOf(email), hidden) == code : hidden == AccountDesk.Hash($"{email} {code}"));

    private static string PurposeOf(string email) => $"{Kind}:{email}";
}

internal sealed class AskForSignInCodeCommandHandler(ITemporaryNotes notes, IVisitorCookie cookie, IMail mail, ISecretBox secrets, ISettings settings, SampleCustomer sample) : ICommandHandler<AskForSignInCodeCommand, string>
{
    private const int MostForAddress = 5;
    private const int MostForNetwork = 20;
    private static readonly TimeSpan Window = TimeSpan.FromHours(1);

    public async Task<Result<string>> HandleAsync(AskForSignInCodeCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        var email = SignInCodes.ReadEmail(command.Email, checks);
        if (checks.Error is { } error)
        {
            return error;
        }

        if (!await settings.GetAsync(ShopFormat.UsesAccounts, ct))
        {
            return AccountErrors.Off;
        }

        if (email == sample.Email && sample.Code is not null)
        {
            return "";
        }

        if (!mail.IsConfigured)
        {
            return AccountErrors.MailAway;
        }

        var owner = AccountDesk.Hash(email);
        if (!await notes.MayTryAsync("shop-sign-in-ask", AccountDesk.Hash(cookie.Network), MostForNetwork, Window, ct) || !await notes.MayTryAsync("shop-sign-in-ask", owner, MostForAddress, Window, ct))
        {
            return AccountErrors.TooManyCodes;
        }

        var code = RandomNumberGenerator.GetInt32(1_000_000).ToString("D6", CultureInfo.InvariantCulture);
        await notes.AddAsync(SignInCodes.Kind, owner, SignInCodes.Hide(secrets, email, code), SignInCodes.Lifetime, most: 1, ct);
        var shop = await settings.GetAsync(ShopFormat.Name, ct) is { Length: > 0 } name ? name : "AnyShop";
        string Say(string text) => MailText.Say(command.IsVietnamese, text, ("shop", shop), ("code", code));
        var sent = await mail.SendAsync(email, shop, Say(MailText.CodeSubject), $"{Say(MailText.CodeLine)}\n\n{Say(MailText.CodeNote)}", ct);
        // Whether an address exists is not for strangers either, so only a mail server that is away is worth a word.
        return sent is MailOutcome.Away or MailOutcome.NotNow ? AccountErrors.MailAway : "";
    }
}

internal sealed class SignInWithCodeCommandHandler(ITemporaryNotes notes, IVisitorCookie cookie, IShopAccountRepository accounts, ISecretBox secrets, ISettings settings, SampleCustomer sample, IUnitOfWork unitOfWork, TimeProvider clock) : ICommandHandler<SignInWithCodeCommand, string>
{
    /// <summary>With a million codes, five tries find nothing.</summary>
    private const int MostTries = 5;

    /// <summary>From all networks together. More than one person needs, and too few to guess.</summary>
    private const int MostTriesForAddress = 30;

    public async Task<Result<string>> HandleAsync(SignInWithCodeCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        var email = SignInCodes.ReadEmail(command.Email, checks);
        var code = string.Concat((command.Code ?? "").Where(char.IsAsciiDigit));
        checks.That(code.Length == 6, "code", "The code has six digits.");
        if (checks.Error is { } error)
        {
            return error;
        }

        if (!await settings.GetAsync(ShopFormat.UsesAccounts, ct))
        {
            return AccountErrors.Off;
        }

        var owner = AccountDesk.Hash(email);
        if (!await notes.MayTryAsync("shop-sign-in-try", AccountDesk.Hash($"{email} {cookie.Network}"), MostTries, SignInCodes.Lifetime, ct)
            || !await notes.MayTryAsync("shop-sign-in-try", owner, MostTriesForAddress, SignInCodes.Lifetime, ct))
        {
            return AccountErrors.TooManyTries;
        }

        var secret = AccountDesk.NewSecret();
        var signedIn = await unitOfWork.InTransactionAsync<string>($"shop-account:{owner}", async () =>
        {
            // Under the lock, so two requests at the same moment cannot use the same code.
            var isRight = email == sample.Email ? code == sample.Code : SignInCodes.IsRight(secrets, email, code, (await notes.FindLatestAsync(SignInCodes.Kind, owner, ct))?.Text);
            if (!isRight)
            {
                return AccountErrors.WrongCode;
            }

            await notes.ClearAsync(SignInCodes.Kind, owner, ct);
            var now = clock.GetUtcNow();
            if (await accounts.FindByEmailAsync(email, ct) is not { } account)
            {
                accounts.Add(account = ShopAccount.Create(email, now));
            }

            // Always a new secret, so nobody can prepare one for somebody else.
            accounts.Add(ShopAccountSession.Start(account.Id, AccountDesk.Hash(secret), now));
            await unitOfWork.SaveChangesAsync(ct);
            return "";
        }, ct);
        if (signedIn.IsSuccess)
        {
            cookie.Write(secret, ShopAccountSession.Lifetime);
        }

        return signedIn;
    }
}

internal sealed class SignOutOfShopCommandHandler(IVisitorCookie cookie, AccountDesk desk, IShopAccountRepository accounts) : ICommandHandler<SignOutOfShopCommand, string>
{
    public async Task<Result<string>> HandleAsync(SignOutOfShopCommand command, CancellationToken ct)
    {
        if (cookie.Secret is { } secret)
        {
            if (command.IsEverywhere && await desk.FindIdAsync(ct) is { } id)
            {
                await accounts.EndSessionsAsync(id, ct);
            }

            await accounts.EndSessionAsync(AccountDesk.Hash(secret), ct);
            cookie.Forget();
        }

        return "";
    }
}
