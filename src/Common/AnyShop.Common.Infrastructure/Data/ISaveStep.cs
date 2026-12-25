namespace AnyShop.Common.Infrastructure.Data;

/// <summary>Adds what follows from the changes that are about to be saved, in the same transaction.</summary>
public interface ISaveStep
{
    void Prepare(AnyShopDbContext db);
}
