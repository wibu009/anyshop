namespace AnyShop.Common.Application.Data;

/// <summary>
/// The read side. Query handlers write LINQ projections on it, so they fetch only the columns they return and
/// track nothing. Changes go through repositories.
/// </summary>
public interface IReadDb
{
    IQueryable<T> Query<T>()
        where T : class;
}
