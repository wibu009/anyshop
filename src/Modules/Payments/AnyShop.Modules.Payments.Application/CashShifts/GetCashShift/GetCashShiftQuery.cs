using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Payments.Application.CashShifts.GetCashShift;

public sealed record GetCashShiftQuery(Guid Id) : IQuery<CashShiftResponse>;
