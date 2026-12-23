using AnyShop.Common.Domain;

namespace AnyShop.Modules.Payments.Contracts;

public sealed record RefundInfo(Guid Id, Guid? ReturnId, string Method, decimal Amount, DateTimeOffset CreatedAt, Actor Actor);
