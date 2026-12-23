using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Inventory.Application.Units.ChangeUnitNote;

internal sealed class ChangeUnitNoteCommandHandler(UnitDesk desk) : ICommandHandler<ChangeUnitNoteCommand, UnitResponse>
{
    public async Task<Result<UnitResponse>> HandleAsync(ChangeUnitNoteCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        var note = checks.OptionalText(command.Note, "note", "Note", 500);
        if (checks.Error is { } error)
        {
            return error;
        }

        if (await desk.LockAsync(command.Id, ct) is not { } unit)
        {
            return UnitDesk.NotFound;
        }

        unit.ChangeNote(note);
        return UnitResponse.From(unit);
    }
}
