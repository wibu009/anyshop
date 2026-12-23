using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Payments.Application.CashShifts.GetCashShift;

[Requires(Permission.ManageCash)]
public sealed record GetCashShiftQuery(Guid Id) : IQuery<CashShiftResponse>;
