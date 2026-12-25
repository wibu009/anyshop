using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Payments.Domain.CashShifts;

namespace AnyShop.Modules.Payments.Application.CashShifts;

/// <summary>Finds the drawer for cash at a location. If only one is open, nobody has to choose.</summary>
internal sealed class ShiftFinder(ICashShiftRepository shifts)
{
    /// <summary>Nobody closes the shift before the transaction ends.</summary>
    public Task<Result<CashShift>> KeepOpenAsync(Guid locationId, Guid? chosenId, CancellationToken ct) => FindAsync(locationId, chosenId, shifts.KeepOpenAsync, ct);

    /// <summary>Nobody else changes its cash either, for cash that leaves it.</summary>
    public Task<Result<CashShift>> LockAsync(Guid locationId, Guid? chosenId, CancellationToken ct) => FindAsync(locationId, chosenId, shifts.LockAsync, ct);

    /// <param name="lockShift">Checks the shift again after it was locked, because it may have been closed in between.</param>
    private async Task<Result<CashShift>> FindAsync(Guid locationId, Guid? chosenId, Func<Guid, CancellationToken, Task<CashShift?>> lockShift, CancellationToken ct)
    {
        if (chosenId is not { } id)
        {
            var open = await shifts.GetOpenIdsAsync(locationId, ct);
            if (open.Count != 1)
            {
                return open.Count == 0 ? CashShiftErrors.NoneOpen : CashShiftErrors.SeveralOpen;
            }

            id = open[0];
        }

        return await lockShift(id, ct) is not { } shift || shift.LocationId != locationId ? CashShiftErrors.NotFound
            : shift.IsOpen ? shift
            : CashShiftErrors.Closed;
    }
}
