using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Accounting.Domain.Invoices;

public static class InvoiceErrors
{
    public static readonly Error Unknown = Error.NotFound("This invoice does not exist.");
    public static readonly Error UnknownOrder = Error.NotFound("This order does not exist.");
    public static readonly Error UnknownProvider = Error.NotFound("AnyShop does not know this provider.");
    public static readonly Error NotConnected = Error.Conflict("invoices_not_connected", "No provider of electronic invoices is connected. The owner does it on the page \"Invoices\".");
    public static readonly Error Connected = Error.Conflict("invoices_connected", "Another account is connected already. Disconnect it first.");
    public static readonly Error NoKey = Error.Conflict("no_secret_key", "The server has no key for secrets yet, so it cannot keep this one. docs/OPERATIONS.md says how to set it.");
    public static readonly Error NoAnswer = Error.Conflict("provider_silent", "The provider does not answer at the moment. Nothing was saved. Try again in a few minutes.");
    public static readonly Error GoodsStillHere = Error.Conflict("goods_still_here", "The customer does not have the goods yet. The invoice is written when they do.");
    public static readonly Error NothingLeft = Error.Conflict("nothing_to_invoice", "Everything came back, so there is nothing to write an invoice for.");
    public static readonly Error Exists = Error.Conflict("invoice_exists", "This order has an invoice already, or one that waits for the provider. Look at it first.");
    public static readonly Error NotIssued = Error.Conflict("invoice_not_issued", "Only an invoice that counts now can be replaced.");
    public static readonly Error Adjusted = Error.Conflict("invoice_adjusted", "Goods from this invoice came back, and another invoice takes them off. So it cannot be replaced any more. Ask your accountant, and correct it in the portal of the provider.");
    public static readonly Error MayExist = Error.Conflict("invoice_may_exist", "Nobody knows yet whether the provider has this invoice, because an answer got lost. Try it again without a change, so AnyShop can ask.");
    public static readonly Error GivenUp = Error.Forbidden("Somebody gave an invoice of this order up, maybe because it was written in the portal. Only somebody who keeps the books may write another one.");
    public static readonly Error BuyerHidden = Error.Forbidden("This invoice has the details of a person. Your role may not see them.");
    public static readonly Error NotRefused = Error.Conflict("invoice_not_refused", "Only an invoice that the provider refused can be tried again or given up.");
}
