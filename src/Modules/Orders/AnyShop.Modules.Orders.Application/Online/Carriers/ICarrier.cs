using AnyShop.Modules.Orders.Domain.Online;

namespace AnyShop.Modules.Orders.Application.Online.Carriers;

/// <summary>
/// The contract of a carrier. It only translates: it knows how to talk to one company, and nothing about orders or the
/// database. Every implementation must pass the contract tests.
/// </summary>
public interface ICarrier
{
    CarrierInfo Info { get; }

    /// <summary>Where the carrier can fetch goods for this account. It also shows whether the key is right.</summary>
    Task<CarrierAnswer<IReadOnlyList<PickUpPlace>>> GetPickUpsAsync(CarrierAccount account, CancellationToken ct);

    /// <summary>What it costs to bring a parcel to the customer, and when it arrives. Nothing is ordered.</summary>
    Task<CarrierAnswer<CarrierQuote>> QuoteAsync(CarrierAccount account, Parcel parcel, CancellationToken ct);

    /// <summary>Asks the carrier to come. The same reference again gives the same parcel and never a second one.</summary>
    Task<CarrierAnswer<CarrierAcceptance>> BookAsync(CarrierAccount account, Parcel parcel, CancellationToken ct);

    /// <summary>What became of a parcel.</summary>
    /// <param name="code">The code of the carrier, or empty if its answer to the booking got lost.</param>
    /// <returns>Unknown only if the carrier clearly says that it has no such parcel.</returns>
    Task<CarrierAnswer<CarrierNews>> AskAsync(CarrierAccount account, string? code, string reference, CancellationToken ct);

    /// <summary>Tells the carrier not to come. Refused if it has the goods already.</summary>
    Task<CarrierAnswer<CarrierDone>> CancelAsync(CarrierAccount account, string code, CancellationToken ct);

    /// <summary>What the shop sticks on the parcel.</summary>
    Task<CarrierAnswer<CarrierLabel>> GetLabelAsync(CarrierAccount account, string code, CancellationToken ct);

    /// <summary>
    /// Which parcel a message is about. Carriers do not sign their messages, so nothing else in it counts: the shop asks the
    /// carrier itself.
    /// </summary>
    string? ReadCode(IReadOnlyDictionary<string, string> message);
}

/// <param name="Key">Never changes, because connections refer to it.</param>
/// <param name="TokenHelp">Where the owner finds the key of the account.</param>
/// <param name="CodeHelp">Null if the carrier wants nothing besides the key.</param>
/// <param name="GivesDay">It says before the order when the goods arrive. Otherwise the settings of the shop count.</param>
public sealed record CarrierInfo(string Key, string Name, string Currency, string TokenHelp, string? CodeHelp, bool GivesDay);

public enum CarrierEnvironment
{
    /// <summary>A simulator on the developer's own computer. Only in Development.</summary>
    Practice,

    /// <summary>The test system of the carrier. Nobody comes.</summary>
    Sandbox,
    Live,
}

/// <summary>The account of the shop at a carrier, with a readable key. Never save, log or return it.</summary>
public sealed record CarrierAccount(CarrierEnvironment Environment, string Token, string? Code, string PickUpId)
{
    // A record would print its values.
    public override string ToString() => $"Carrier account ({Environment})";
}

/// <summary>What a carrier said. Without a value and without a refusal, there was no answer, so nobody knows (rule 6.7).</summary>
/// <param name="Refusal">Why it does not do it, in the words of the carrier.</param>
/// <param name="IsUnknown">It has no such parcel. This is the only refusal that proves something about a parcel.</param>
/// <param name="IsLockedOut">It does not talk to the shop at all, for example because the key is over. That says nothing about a parcel.</param>
public sealed record CarrierAnswer<T>(T? Value, string? Refusal, bool IsUnknown = false, bool IsLockedOut = false)
    where T : class
{
    public static CarrierAnswer<T> None { get; } = new(null, null);

    public static CarrierAnswer<T> Unknown { get; } = new(null, "The carrier does not know this parcel.", IsUnknown: true);

    public static CarrierAnswer<T> LockedOut(string? why) => Refused(why ?? "The key is not accepted. It may be over, or it only works from other servers.") with { IsLockedOut = true };

    /// <summary>The same without a value, for another question.</summary>
    public CarrierAnswer<TOther> As<TOther>()
        where TOther : class => new(null, Refusal, IsUnknown, IsLockedOut);

    public static CarrierAnswer<T> Refused(string? why) => new(null, string.IsNullOrWhiteSpace(why) ? "The carrier refused it and gave no reason." : why.Length <= 250 ? why : $"{why[..249]}…");

    public static implicit operator CarrierAnswer<T>(T value) => new(value, null);
}

public sealed record PickUpPlace(string Id, string Name, string Address);

/// <param name="Reference">Unique, and at most 50 letters.</param>
/// <param name="Collect">Cash from the customer.</param>
/// <param name="Value">What the goods are worth, for the case that they get lost.</param>
/// <param name="MayOpen">The customer may look inside before paying.</param>
public sealed record Parcel(string Reference, Receiver To, ParcelBox Box, decimal Collect, decimal Value, bool MayOpen, string? Note, IReadOnlyList<ParcelItem> Items);

/// <param name="Street">Without the ward and the province.</param>
public sealed record Receiver(string Name, string Phone, string Street, string Ward, string Province);

public sealed record ParcelItem(string Name, string Sku, decimal Quantity, decimal Price);

/// <param name="ArriveOn">If the goods left the shop today. Empty if the carrier does not say it.</param>
public sealed record CarrierQuote(decimal Fee, DateOnly? ArriveOn);

public sealed record CarrierAcceptance(string Code, decimal? Fee, DateOnly? ArriveOn);

/// <param name="Collects">The cash that the carrier takes from the customer now. People can change it at the carrier.</param>
/// <param name="IsPaidOut">The carrier says that it paid this cash to the shop.</param>
/// <param name="Reason">Why it did not work, in the words of the carrier.</param>
/// <param name="Fee">What it charges the shop, if it says it here.</param>
public sealed record CarrierNews(string Code, CarrierStage Stage, DateOnly? ArriveOn, decimal? Collects, bool IsPaidOut, string? Reason, decimal? Fee = null);

/// <param name="Page">A page of the carrier to print.</param>
/// <param name="Pdf">Or the label itself.</param>
public sealed record CarrierLabel(Uri? Page, byte[]? Pdf);

public sealed record CarrierDone
{
    public static CarrierDone Instance { get; } = new();
}

/// <param name="HasSimulator">Only in Development. Elsewhere, nobody can choose the practice system.</param>
public sealed record CarrierRules(bool HasSimulator)
{
    public IReadOnlyList<CarrierEnvironment> Environments => [.. Enum.GetValues<CarrierEnvironment>().Where(e => HasSimulator || e != CarrierEnvironment.Practice)];
}
