using AnyShop.Common.Application;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Domain.Categories;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Catalog.Application.Categories;

/// <summary>All categories, in the order of the shop. The ones inside of another one follow it.</summary>
[SignedIn]
public sealed record GetCategoriesQuery : IQuery<IReadOnlyList<CategoryResponse>>;

/// <param name="Path">With the one that it is in, such as <c>Drinks > Tea</c>.</param>
public sealed record CategoryResponse(Guid Id, string Name, string Path, Guid? ParentId, string Slug, int Position);

/// <param name="Id">Chosen by the client, so repeating it changes nothing.</param>
[Requires(Permission.ManageProducts)]
public sealed record SaveCategoryCommand(Guid Id, string? Name, Guid? ParentId, int Position) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => CategoryLock.Key;
}

/// <summary>Its products stay, and are in no category then.</summary>
[Requires(Permission.ManageProducts)]
public sealed record RemoveCategoryCommand(Guid Id) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => CategoryLock.Key;
}

internal static class CategoryLock
{
    public const string Key = "categories";

    public static readonly Error HasOthers = Error.Conflict("category_in_use", "There are other categories in this one. Remove or move them first.");
    public static readonly Error Unknown = Error.InvalidField("categoryId", "This category does not exist any more.");
}

internal sealed class GetCategoriesQueryHandler(IReadDb db) : IQueryHandler<GetCategoriesQuery, IReadOnlyList<CategoryResponse>>
{
    public async Task<Result<IReadOnlyList<CategoryResponse>>> HandleAsync(GetCategoriesQuery query, CancellationToken ct)
    {
        var all = await db.Query<Category>().OrderBy(c => c.Position).ThenBy(c => c.Name).ToListAsync(ct);
        return all.Where(c => c.ParentId is null).SelectMany(c => all.Where(inner => inner.ParentId == c.Id).Prepend(c))
            .Select(c => new CategoryResponse(c.Id, c.Name, c.PathIn(all), c.ParentId, c.Slug, c.Position)).ToList();
    }
}

internal sealed class SaveCategoryCommandHandler(ICategoryRepository categories) : ICommandHandler<SaveCategoryCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(SaveCategoryCommand command, CancellationToken ct)
    {
        var all = await categories.GetAllAsync(ct);
        if (all.FirstOrDefault(c => c.Id == command.Id) is { } existing)
        {
            var changed = existing.Change(command.Name, command.ParentId, command.Position, all);
            return changed.IsSuccess ? existing.Id : changed.Error;
        }

        if (command.Id == Guid.Empty)
        {
            return Error.InvalidField("id", "The request needs its own ID.");
        }

        var created = Category.Create(command.Id, command.Name, command.ParentId, command.Position, all);
        if (!created.IsSuccess)
        {
            return created.Error;
        }

        categories.Add(created.Value);
        return command.Id;
    }
}

internal sealed class RemoveCategoryCommandHandler(ICategoryRepository categories) : ICommandHandler<RemoveCategoryCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(RemoveCategoryCommand command, CancellationToken ct)
    {
        var all = await categories.GetAllAsync(ct);
        if (all.Any(c => c.ParentId == command.Id))
        {
            return CategoryLock.HasOthers;
        }

        if (all.FirstOrDefault(c => c.Id == command.Id) is { } category)
        {
            categories.Remove(category);
        }

        return command.Id;
    }
}
