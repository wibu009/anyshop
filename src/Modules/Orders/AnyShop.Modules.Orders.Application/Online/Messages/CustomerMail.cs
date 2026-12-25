using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Orders.Domain.Online;

namespace AnyShop.Modules.Orders.Application.Online.Messages;

/// <summary>Which messages the shop sends to its customers.</summary>
public static class CustomerMail
{
    /// <summary>What sends a message, in the outbox.</summary>
    public const string Work = "customer-message";

    private const string Group = "Messages to customers";

    public static readonly ChoiceSetting Language = new("mail-language", Group, "Language of the messages",
        "Customers who leave an email address get messages about their order in this language. The server needs a mail server for it.", "English", ["English", "Vietnamese"]);

    public static readonly IReadOnlyDictionary<OrderNews, YesNoSetting> Kinds = new Dictionary<OrderNews, YesNoSetting>
    {
        [OrderNews.Placed] = new("mail-placed", Group, "Order received", "With what was ordered and the link to follow the order.", true),
        [OrderNews.Paid] = new("mail-paid", Group, "Money received", "When everything has arrived that the customer pays in advance, also if it is only a deposit.", true),
        [OrderNews.ReadyForPickup] = new("mail-ready", Group, "Ready to be picked up", "When somebody of the shop has packed an order that the customer collects.", true),
        [OrderNews.Sent] = new("mail-sent", Group, "On its way", "When the goods leave the shop.", true),
        [OrderNews.Delivered] = new("mail-delivered", Group, "Delivered", "When the goods are with the customer.", true),
        [OrderNews.Cancelled] = new("mail-cancelled", Group, "Cancelled", "When an order is cancelled or ends by itself.", true),
        [OrderNews.Refunded] = new("mail-refunded", Group, "Money paid back", "Every time the customer gets money back.", true),
    };

    internal static readonly IReadOnlyList<SettingDefinition> Settings = [Language, .. Kinds.Values];
}
