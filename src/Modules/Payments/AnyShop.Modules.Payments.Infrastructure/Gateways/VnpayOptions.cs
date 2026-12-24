namespace AnyShop.Modules.Payments.Infrastructure.Gateways;

/// <summary>
/// The server calls only these addresses. They come from the configuration of the server, never from a person who is
/// signed in (docs/SECURITY.md).
/// </summary>
public sealed record VnpayOptions
{
    public Uri Sandbox { get; init; } = new("https://sandbox.vnpayment.vn/");
    public Uri LivePage { get; init; } = new("https://pay.vnpay.vn/vpcpay.html");
    public Uri LiveApi { get; init; } = new("https://merchant.vnpay.vn/merchant_webapi/api/transaction");

    /// <summary>Only set in Development.</summary>
    public Uri? Simulator { get; init; }

    /// <summary>VNPAY asks who sends a request, and only writes it down.</summary>
    public string ServerIp { get; init; } = "127.0.0.1";
}
