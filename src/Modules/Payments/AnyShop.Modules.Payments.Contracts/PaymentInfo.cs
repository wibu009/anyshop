using AnyShop.Common.Domain;

namespace AnyShop.Modules.Payments.Contracts;

public sealed record PaymentInfo(Guid Id, string Method, decimal Amount, DateTimeOffset CreatedAt, Actor Actor);
