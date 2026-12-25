namespace AnyShop.Modules.Configuration.Contracts;

/// <summary>Money on gift cards stays money after the shop stopped selling them. The payments module implements it.</summary>
public interface IOpenGiftCards
{
    Task<bool> AnyAsync(CancellationToken ct);
}
