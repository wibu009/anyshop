using System.Globalization;
using System.Reflection;
using System.Text.Json;
using AnyShop.Common.Domain;
using AnyShop.Modules.Orders.Domain.Online;

namespace AnyShop.Modules.Orders.Application.Online.Messages;

/// <summary>
/// The words of the messages. The English text is the key of its translation. Nothing that a customer typed is in them,
/// because anybody could order with the address of somebody else and write to them in the name of the shop.
/// </summary>
internal static class MailText
{
    internal static readonly IReadOnlyDictionary<OrderNews, (string Subject, string Body)> English = new Dictionary<OrderNews, (string, string)>
    {
        [OrderNews.Placed] = ("Your order {number}", "Thank you for your order {number}."),
        [OrderNews.Paid] = ("We have your money for order {number}", "Your payment for order {number} has arrived. We prepare your order now."),
        [OrderNews.ReadyForPickup] = ("Your order {number} is ready", "Your order {number} is ready. You can pick it up in the shop."),
        [OrderNews.Sent] = ("Your order {number} is on its way", "Your order {number} has left the shop."),
        [OrderNews.Delivered] = ("Your order {number} has arrived", "Your order {number} was delivered. Enjoy it!"),
        [OrderNews.Cancelled] = ("Your order {number} was cancelled", "Your order {number} was cancelled. If you paid already, you get your money back."),
        [OrderNews.Refunded] = ("Money back for order {number}", "We paid money back for order {number}. Until now you got back {refunded}."),
    };

    internal const string CodeSubject = "{code} is your code for {shop}";
    internal const string CodeLine = "Your code for {shop}: {code}";
    internal const string CodeNote = "It works for ten minutes. If you did not ask for it, somebody mistyped their address, and you can ignore this message. Never tell the code to anybody.";
    internal const string Total = "Total: {total}";
    internal const string Carrier = "Carrier: {carrier}, {code}";
    internal const string OwnLink = "Follow your order here. Whoever has this link can see the order, and cancel it until it is paid or sent: {link}";
    internal const string FindLink = "Follow your order with its number and your phone number: {link}";
    internal const string Reason = "You get this message because somebody ordered at {shop} with this address.";

    internal static IEnumerable<string> All => [.. English.Values.SelectMany(t => new[] { t.Subject, t.Body }), Total, Carrier, OwnLink, FindLink, Reason, CodeSubject, CodeLine, CodeNote];

    internal static readonly IReadOnlyDictionary<string, string> Vietnamese = Load();

    public static string Say(bool isVietnamese, string text, params (string Name, string Value)[] values)
    {
        var said = isVietnamese ? Vietnamese.GetValueOrDefault(text, text) : text;
        return values.Aggregate(said, (all, value) => all.Replace($"{{{value.Name}}}", value.Value, StringComparison.Ordinal));
    }

    public static string Money(bool isVietnamese, decimal amount, Currency currency)
    {
        var text = amount.ToString($"N{currency.Decimals}", CultureInfo.InvariantCulture);
        return isVietnamese
            ? $"{text.Replace(',', ' ').Replace('.', ',').Replace(' ', '.')} {(currency.Code == "VND" ? "₫" : currency.Code)}"
            : $"{text} {currency.Code}";
    }

    private static Dictionary<string, string> Load()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("vi.mail.json")!;
        return JsonSerializer.Deserialize<Dictionary<string, string>>(stream)!;
    }
}
