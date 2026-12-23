using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Inventory.Domain.Suppliers;

public sealed class Supplier
{
    private Supplier()
    {
    }

    public Guid Id { get; private set; }
    public string Name { get; private set; } = null!;
    public string? Phone { get; private set; }
    public string? Note { get; private set; }

    /// <summary>Not offered for new receipts. Old receipts keep it.</summary>
    public bool IsArchived { get; private set; }

    public static Result<Supplier> Create(string? name, string? phone, string? note)
    {
        var supplier = new Supplier { Id = Guid.CreateVersion7() };
        var changed = supplier.Change(name, phone, note, isArchived: false);
        return changed.IsSuccess ? supplier : changed.Error;
    }

    public Result Change(string? name, string? phone, string? note, bool isArchived)
    {
        var checks = new InputChecks();
        var newName = checks.Text(name, "name", "Name", 200);
        var (newPhone, newNote) = (checks.OptionalText(phone, "phone", "Phone", 50), checks.OptionalText(note, "note", "Note", 1000));
        if (checks.Error is { } error)
        {
            return error;
        }

        (Name, Phone, Note, IsArchived) = (newName, newPhone, newNote, isArchived);
        return Result.Success;
    }
}
