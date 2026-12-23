namespace AnyShop.Modules.Payments.Contracts;

public sealed record OrderMoney(IReadOnlyList<PaymentInfo> Payments, IReadOnlyList<RefundInfo> Refunds);
