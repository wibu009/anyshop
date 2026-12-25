using System.Text.RegularExpressions;
using AnyShop.Common.Domain;

namespace AnyShop.Modules.Accounting.Domain.Invoices;

/// <summary>Who is on the invoice. Everything is empty for a customer who does not want one.</summary>
/// <param name="Name">A person.</param>
/// <param name="TaxCode">Of the company, or of a person.</param>
/// <param name="Email">Where the provider sends the invoice. The shop forgets it as soon as the invoice is issued.</param>
public sealed partial record InvoiceBuyer(string? Name, string? Company, string? TaxCode, string? Address, string? Email)
{
    public static InvoiceBuyer Nobody { get; } = new(null, null, null, null, null);

    /// <summary>It says something about a person, and not only about a company.</summary>
    public bool IsPersonal => Name is not null || Email is not null || (Company is null && !IsNobody);

    /// <summary>What people see who may not see contact details.</summary>
    public InvoiceBuyer Masked() => !IsPersonal ? this : Company is null ? Nobody : this with { Name = null, Email = null };

    public bool IsNobody => Name is null && Company is null && TaxCode is null;

    public static InvoiceBuyer Read(InputChecks checks, string? name, string? company, string? taxCode, string? address, string? email)
    {
        var buyer = new InvoiceBuyer(
            checks.OptionalText(name, "name", "The name", 200), checks.OptionalText(company, "company", "The company", 400),
            checks.OptionalText(taxCode, "taxCode", "The tax code", 20), checks.OptionalText(address, "address", "The address", 400), checks.OptionalText(email, "email", "The email address", 200));
        checks.That(buyer.TaxCode is null || Code().IsMatch(buyer.TaxCode), "taxCode", "A tax code has 10 digits, 10 digits with a dash and 3 more, or 12 digits.");
        checks.That(buyer.TaxCode is null || buyer.Company is not null || buyer.Name is not null, "company", "Enter whose tax code this is.");
        checks.That(buyer.Company is null || buyer.TaxCode is not null, "taxCode", "An invoice for a company needs its tax code.");
        checks.That(buyer.Company is null || buyer.Address is not null, "address", "An invoice for a company needs its address.");
        checks.That(buyer.Email is null || Mail().IsMatch(buyer.Email), "email", "Enter an email address such as name@example.com.");
        return buyer;
    }

    [GeneratedRegex(@"^(\d{10}|\d{10}-\d{3}|\d{12})\z", RegexOptions.CultureInvariant)]
    private static partial Regex Code();

    [GeneratedRegex(@"^[^@\s,;<>]+@[^@\s,;<>]+\.[^@\s,;<>]+\z", RegexOptions.CultureInvariant)]
    private static partial Regex Mail();
}
