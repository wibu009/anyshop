using System.Security.Cryptography;
using AnyShop.Common.Domain;

namespace AnyShop.Modules.Accounting.Domain.Invoices;

public enum InvoiceKind
{
    Original,

    /// <summary>Takes something off an invoice, because goods came back.</summary>
    Adjustment,

    /// <summary>Counts in place of an invoice with a mistake.</summary>
    Replacement,
}

public enum InvoiceStatus
{
    /// <summary>The provider was not asked yet, or did not answer yet.</summary>
    Waiting,

    /// <summary>It has a number, and nobody changes it any more (rule 10.3).</summary>
    Issued,

    /// <summary>The provider does not accept it. Somebody has to look at it.</summary>
    Refused,

    /// <summary>It never became an invoice, and nobody tries it any more.</summary>
    Dropped,
}

/// <summary>One electronic invoice. Its ID is also the key at the provider, so asking twice never makes two invoices.</summary>
public sealed class Invoice
{
    public const int MostLetters = 500;

    private Invoice()
    {
    }

    public Guid Id { get; private set; }
    public Guid AccountId { get; private set; }
    public Guid OrderId { get; private set; }
    public string OrderNumber { get; private set; } = null!;
    public InvoiceKind Kind { get; private set; }

    /// <summary>The invoice that this one adjusts or replaces.</summary>
    public Guid? RefersToId { get; private set; }

    /// <summary>Only for an adjustment.</summary>
    public Guid? ReturnId { get; private set; }

    /// <summary>Returns that were over before the invoice was written, so its lines do not have these goods.</summary>
    public IReadOnlyList<Guid> CoveredReturnIds { get; private set; } = [];
    public InvoiceContent Content { get; private set; } = null!;
    public InvoiceStatus Status { get; private set; }

    /// <summary>What went wrong, or what somebody should compare.</summary>
    public string? Problem { get; private set; }

    /// <summary>The problem is in the words of the provider. Otherwise there was no answer at all.</summary>
    public bool HasReason { get; private set; }

    /// <summary>So many tries in a row had no usable answer.</summary>
    public int Failures { get; private set; }

    /// <summary>When the provider was asked to issue it for the last time. As long as it is set, the provider may have an invoice.</summary>
    public DateTimeOffset? TriedAt { get; private set; }

    /// <summary>The kind of form that the provider was asked for, such as <c>1/001</c>. The account can have another one since.</summary>
    public string? Form { get; private set; }

    /// <summary>For example <c>C26MAA</c>.</summary>
    public string? Series { get; private set; }
    public string? Number { get; private set; }

    /// <summary>With it, the buyer finds the invoice at the provider.</summary>
    public string? LookupCode { get; private set; }

    /// <summary>The code of the tax office, if the provider had it in its answer.</summary>
    public string? TaxOfficeCode { get; private set; }
    public DateTimeOffset? IssuedAt { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public Actor Actor { get; private set; } = null!;

    public static Invoice For(Guid id, Guid accountId, Guid orderId, string orderNumber, InvoiceContent content, IReadOnlyList<Guid> coveredReturnIds, Actor actor, DateTimeOffset now) =>
        new()
        {
            Id = id, AccountId = accountId, OrderId = orderId, OrderNumber = orderNumber, Kind = InvoiceKind.Original, Content = content, CoveredReturnIds = coveredReturnIds,
            Actor = actor, CreatedAt = now,
        };

    /// <summary>For goods that came back. Its ID follows from the return, so there is never a second one.</summary>
    public Invoice Adjust(Guid returnId, IReadOnlyList<InvoiceLine> lines, Actor actor, DateTimeOffset now) =>
        new()
        {
            Id = IdFor(returnId), AccountId = AccountId, OrderId = OrderId, OrderNumber = OrderNumber, Kind = InvoiceKind.Adjustment, RefersToId = Id, ReturnId = returnId,
            Content = Content with { Lines = lines }, Actor = actor, CreatedAt = now,
        };

    /// <summary>The same goods for another buyer, because the details were wrong.</summary>
    public Invoice Replace(Guid id, InvoiceBuyer buyer, Actor actor, DateTimeOffset now) =>
        new()
        {
            Id = id, AccountId = AccountId, OrderId = OrderId, OrderNumber = OrderNumber, Kind = InvoiceKind.Replacement, RefersToId = Id, CoveredReturnIds = CoveredReturnIds,
            Content = Content with { Buyer = buyer }, Actor = actor, CreatedAt = now,
        };

    /// <summary>Right before the provider is asked.</summary>
    public void Try(string form, string series, DateTimeOffset now) => (Form, Series, TriedAt) = (form, series, now);

    /// <param name="note">Something that somebody should compare. Nothing can be added later.</param>
    public void Issue(string number, string? lookupCode, string? taxOfficeCode, string? note, DateTimeOffset now) =>
        (Status, Number, LookupCode, TaxOfficeCode, IssuedAt, Problem, Failures, Content) =
            (InvoiceStatus.Issued, number, lookupCode, taxOfficeCode, now, note, 0, Content with { Buyer = Content.Buyer with { Email = null } });

    /// <summary>The provider said no, and it has no such invoice. So the next try does not have to wait.</summary>
    public void Refuse(string problem) => (Status, Problem, TriedAt) = (InvoiceStatus.Refused, Cut(problem), null);

    /// <summary>Nobody can ask the provider. It may still have the invoice from an earlier try.</summary>
    public void Stop(string problem) => (Status, Problem) = (InvoiceStatus.Refused, Cut(problem));

    /// <summary>The provider did not even look at the last try.</summary>
    /// <param name="before">How it was before this try.</param>
    public void TakeBackTry(Invoice before) => (Form, Series, TriedAt) = (before.Form, before.Series, before.TriedAt);

    /// <summary>Nobody knows what happened. The shop asks again (rule 10.4).</summary>
    public void Fail(string problem, bool hasReason) => (Failures, Problem, HasReason) = (Failures + 1, Cut(problem), hasReason);

    /// <summary>Somebody repaired what the provider did not like.</summary>
    public void Again(InvoiceContent content, IReadOnlyList<Guid> coveredReturnIds) =>
        (Status, Content, CoveredReturnIds, Problem, Failures) = (InvoiceStatus.Waiting, content, coveredReturnIds, null, 0);

    /// <summary>It never became an invoice, so nothing asks for the details of the buyer to be kept.</summary>
    public void Drop() => (Status, Content) = (InvoiceStatus.Dropped, Content with { Buyer = InvoiceBuyer.Nobody });

    /// <summary>Not the same one, because the new order of an exchange has the ID of the return and an invoice of its own.</summary>
    private static Guid IdFor(Guid returnId) => new(SHA256.HashData([.. "invoice for a return"u8, .. returnId.ToByteArray()]).AsSpan(0, 16));

    private static string Cut(string text) => text.Length > MostLetters ? $"{text[..(MostLetters - 1)]}…" : text;
}

/// <summary>What is on the invoice. It never changes after the provider has issued it.</summary>
public sealed record InvoiceContent(InvoiceBuyer Buyer, IReadOnlyList<InvoiceLine> Lines)
{
    public decimal Net => Lines.Sum(l => l.Net);
    public decimal Tax => Lines.Sum(l => l.Tax);
    public decimal Total => Net + Tax;
}

/// <param name="Sku">Null for the delivery.</param>
/// <param name="Net">Without tax, after all discounts. Never negative, also not on an adjustment.</param>
public sealed record InvoiceLine(string Name, string? Sku, decimal Quantity, decimal Net, decimal TaxRate, decimal Tax, UnitOfMeasure Unit = UnitOfMeasure.Piece);
