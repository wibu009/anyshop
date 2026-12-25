namespace AnyShop.Modules.Accounting.Domain.Invoices;

/// <summary>The account of the shop at a provider of electronic invoices.</summary>
public sealed class InvoiceAccount
{
    private InvoiceAccount()
    {
    }

    public Guid Id { get; private set; }

    /// <summary>Which provider AnyShop talks to, such as "viettel".</summary>
    public string Provider { get; private set; } = null!;
    public string Environment { get; private set; } = null!;

    /// <summary>The name for the sign-in there. It begins with the tax code of the shop.</summary>
    public string UserName { get; private set; } = null!;

    /// <summary>The kind of form and the series that new invoices get.</summary>
    public string Form { get; private set; } = null!;
    public string Series { get; private set; } = null!;

    /// <summary>The password, encrypted. Nobody ever sees it again.</summary>
    public string Secret { get; private set; } = null!;

    /// <summary>Why the provider does not talk to the shop any more.</summary>
    public string? Problem { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>It stays after that, because invoices name it. Only its secret is gone.</summary>
    public DateTimeOffset? RemovedAt { get; private set; }

    public static InvoiceAccount Connect(Guid id, string provider, string environment, string userName, string form, string series, string secret, DateTimeOffset now) =>
        new() { Id = id, Provider = provider, Environment = environment, UserName = userName, Form = form, Series = series, Secret = secret, CreatedAt = now };

    /// <summary>Another password or another series of the same account. It also connects it again.</summary>
    public void Change(string form, string series, string secret) => (Form, Series, Secret, Problem, RemovedAt) = (form, series, secret, null, null);

    public void Notice(string? problem) => Problem = problem is { Length: > 300 } ? problem[..300] : problem;

    public void Remove(DateTimeOffset now) => (Secret, Problem, RemovedAt) = ("", null, now);
}
