using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Payments.Domain.Gateways;

public static class GatewayErrors
{
    public static readonly Error Unknown = Error.NotFound("This payment gateway does not exist.");
    public static readonly Error NotSetUp = Error.Conflict("gateway_not_set_up", "Enter the keys of the gateway first.");
    public static readonly Error NotTested = Error.Conflict("gateway_not_tested", "Make a test payment first. It shows that the keys are right and that the messages of the gateway arrive.");

    public static readonly Error NoKey = Error.Conflict("no_secret_key",
        "The server has no key to keep secrets with. Set \"Secrets:Key\" on the server, as the README describes.");

    public static readonly Error NotOffered = Error.Conflict("not_offered", "The shop does not take payments on the internet at the moment.");
    public static readonly Error PaymentNotFound = Error.NotFound("This payment does not exist, or it did not come through a gateway.");
    public static readonly Error RefundNotFound = Error.NotFound("This refund does not exist.");
    public static readonly Error RefundClosed = Error.Conflict("refund_closed", "This refund is already finished.");

    public static readonly Error OneAtATime = Error.Conflict("refund_waiting",
        "Another refund of this payment is still on its way. Wait until the gateway has confirmed it.");

    public static readonly Error SecretsGone = Error.Conflict("secrets_removed",
        "The keys for this payment were removed, so the shop cannot ask the gateway any more. Pay the money back in its portal.");

    public static Error WrongCurrency(string gateway, string currency) =>
        Error.Conflict("wrong_currency", $"{gateway} does not take {currency}, the currency of this shop.");

    public static Error OverPayment(decimal most) => Error.Conflict("refund_too_large", $"At most {DecimalText.Format(most)} of this payment can go back.");
}
