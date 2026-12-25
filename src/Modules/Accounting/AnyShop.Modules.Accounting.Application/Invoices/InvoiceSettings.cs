using AnyShop.Modules.Configuration.Contracts;

namespace AnyShop.Modules.Accounting.Application.Invoices;

public static class InvoiceSettings
{
    private const string Invoices = "Electronic invoices";

    public static readonly YesNoSetting ForEverySale = new("invoice-every-sale", Invoices, "An invoice for every sale",
        "By itself, as soon as a customer has the goods. Without it, somebody asks for each invoice on the page of the order. It needs a provider on the page \"Invoices\".", false);

    public static readonly NumberSetting MinutesToWait = new("invoice-wait", Invoices, "Minutes until then",
        "In this time, the counter can enter the company of the customer. Afterwards, an invoice can only be replaced. The law wants invoices at the time of the sale, so keep it short.", 15, 0, 240);
}

internal static class InvoiceWork
{
    /// <summary>About an order that a customer has now.</summary>
    public const string Sale = "invoice-sale";

    /// <summary>About goods that came back.</summary>
    public const string Return = "invoice-return";

    /// <summary>About an invoice that the provider has to issue.</summary>
    public const string Issue = "invoice";

    /// <summary>About an invoice that was refused, after the account has changed.</summary>
    public const string Again = "invoice-again";

    public static string PurposeOf(Guid accountId) => $"invoice-account:{accountId}";
}

/// <summary>All changes of the invoices of an order take turns.</summary>
internal static class InvoiceLock
{
    public const string Account = "invoice-account";

    public static string Of(Guid orderId) => $"invoice:{orderId}";
}
