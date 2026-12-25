using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Domain.Products;

namespace AnyShop.Modules.Catalog.Domain.Categories;

/// <summary>
/// A shelf on which people look for a product, such as "Drinks" or "Drinks > Tea". It is only for finding things: the product
/// type decides about attributes, taxes and serial numbers.
/// </summary>
public sealed class Category
{
    public const int MostNameLetters = 80;

    /// <summary>Between the names of a category and the one that it is in.</summary>
    public const char Separator = '>';

    private Category()
    {
    }

    public Guid Id { get; private set; }
    public string Name { get; private set; } = null!;

    /// <summary>The one that it is in. There are two levels, because nobody finds anything in more.</summary>
    public Guid? ParentId { get; private set; }

    /// <summary>The address in the web shop. It stays when the name changes, so links keep working.</summary>
    public string Slug { get; private set; } = null!;

    /// <summary>The smallest comes first.</summary>
    public int Position { get; private set; }

    /// <param name="all">The other ones, which must not have the same name in the same place.</param>
    public static Result<Category> Create(Guid id, string? name, Guid? parentId, int position, IReadOnlyCollection<Category> all)
    {
        var category = new Category { Id = id };
        var changed = category.Change(name, parentId, position, all);
        if (!changed.IsSuccess)
        {
            return changed.Error;
        }

        var slug = ProductSearch.SlugOf(category.Name);
        category.Slug = slug;
        for (var n = 2; all.Any(c => c.Slug == category.Slug); n++)
        {
            category.Slug = $"{slug}-{n}";
        }

        return category;
    }

    public Result Change(string? name, Guid? parentId, int position, IReadOnlyCollection<Category> all)
    {
        var checks = new InputChecks();
        var text = checks.Text(name, "name", "The name", MostNameLetters);
        checks.That(!text.Contains(Separator), "name", "A name cannot contain the sign >, because it separates the levels.");
        var parent = parentId is null ? null : all.FirstOrDefault(c => c.Id == parentId);
        checks.That(parentId is null || (parent is { ParentId: null } && parent.Id != Id && all.All(c => c.ParentId != Id)), "parentId", "There are only two levels. Choose a category that is in no other one.");
        checks.That(all.All(c => c.Id == Id || c.ParentId != parentId || !string.Equals(c.Name, text, StringComparison.OrdinalIgnoreCase)), "name", "There is a category with this name already.");
        if (checks.Error is { } error)
        {
            return error;
        }

        (Name, ParentId, Position) = (text, parentId, position);
        return Result.Success;
    }

    /// <summary>With the one that it is in, such as <c>Drinks > Tea</c>.</summary>
    public string PathIn(IEnumerable<Category> all) => ParentId is { } id && all.FirstOrDefault(c => c.Id == id) is { } parent ? $"{parent.Name} {Separator} {Name}" : Name;
}

public interface ICategoryRepository
{
    Task<IReadOnlyList<Category>> GetAllAsync(CancellationToken ct);
    void Add(Category category);
    void Remove(Category category);
}
