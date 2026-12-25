using AnyShop.Modules.Accounting.Domain.Invoices;

namespace AnyShop.Modules.Accounting.Application.Invoices;

/// <summary>
/// The contract of a provider of electronic invoices. It only translates: it knows how to talk to one company, and nothing
/// about orders or the database.
/// </summary>
public interface IInvoiceProvider
{
    ProviderInfo Info { get; }

    /// <summary>The forms and series that the shop registered at the tax office. It also shows whether the password is right.</summary>
    Task<ProviderAnswer<IReadOnlyList<InvoiceForm>>> GetFormsAsync(ProviderAccount account, CancellationToken ct);

    /// <summary>Whether an invoice on one form can adjust or replace one on the other.</summary>
    bool IsSameKind(string form, string other);

    /// <summary>Issues an invoice. The same ID again must never make a second one.</summary>
    Task<ProviderAnswer<IssuedInvoice>> IssueAsync(ProviderAccount account, InvoiceOrder order, CancellationToken ct);

    /// <summary>Whether the provider has issued it, for example because its answer got lost.</summary>
    /// <returns>Unknown only if the provider clearly says that it has no such invoice.</returns>
    Task<ProviderAnswer<IssuedInvoice>> FindAsync(ProviderAccount account, Guid id, CancellationToken ct);

    /// <summary>The invoice as a PDF file.</summary>
    Task<ProviderAnswer<byte[]>> GetFileAsync(ProviderAccount account, string form, string number, CancellationToken ct);
}

/// <param name="Key">Never changes, because accounts refer to it.</param>
/// <param name="Currency">It only writes invoices in this one.</param>
/// <param name="Help">Where the owner finds the name and the password.</param>
public sealed record ProviderInfo(string Key, string Name, string Currency, string Help);

public enum ProviderEnvironment
{
    /// <summary>A simulator on the developer's own computer. Only in Development.</summary>
    Practice,
    Live,
}

/// <param name="HasSimulator">Only in Development. Elsewhere, nobody can choose the practice system.</param>
public sealed record InvoiceRules(bool HasSimulator)
{
    public IReadOnlyList<ProviderEnvironment> Environments => HasSimulator ? [ProviderEnvironment.Practice, ProviderEnvironment.Live] : [ProviderEnvironment.Live];
}

/// <summary>The account of the shop, with a readable password. Never save, log or return it.</summary>
public sealed record ProviderAccount(ProviderEnvironment Environment, string UserName, string Password)
{
    // A record would print its values.
    public override string ToString() => $"Invoice account ({Environment})";
}

public sealed record InvoiceForm(string Form, string Series);

/// <param name="RefersTo">What it adjusts or replaces.</param>
public sealed record InvoiceOrder(Guid Id, InvoiceForm Form, InvoiceKind Kind, InvoiceContent Content, InvoiceReference? RefersTo);
public sealed record InvoiceReference(string Form, string Number, DateTimeOffset IssuedAt);

/// <param name="IssuedAt">Null if the provider does not say it.</param>
public sealed record IssuedInvoice(string Number, string? LookupCode, string? TaxOfficeCode, DateTimeOffset? IssuedAt);

/// <summary>What a provider answered. Without a value and a refusal, nobody knows what happened.</summary>
/// <param name="Refusal">Why not, in the words of the provider.</param>
/// <param name="IsLockedOut">It does not accept the password.</param>
/// <param name="IsUnknown">It has no such invoice.</param>
/// <param name="IsBroken">Something went wrong over there, so the refusal says nothing about the invoice.</param>
/// <param name="IsKnown">It refuses, because it has an invoice with this ID.</param>
public sealed record ProviderAnswer<T>(T? Value, string? Refusal = null, bool IsLockedOut = false, bool IsUnknown = false, bool IsBroken = false, bool IsKnown = false)
    where T : class
{
    public static ProviderAnswer<T> None { get; } = new((T?)null);
    public static ProviderAnswer<T> Unknown { get; } = new(null, IsUnknown: true);

    public static implicit operator ProviderAnswer<T>(T value) => new(value);

    public static ProviderAnswer<T> Refused(string? why) => new(null, why ?? "It gave no reason.");

    public static ProviderAnswer<T> Broken(string? why) => new(null, why, IsBroken: true);

    public static ProviderAnswer<T> LockedOut(string? why) => new(null, why ?? "It gave no reason.", IsLockedOut: true);
}
