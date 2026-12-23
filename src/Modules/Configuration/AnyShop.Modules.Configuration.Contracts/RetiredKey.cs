namespace AnyShop.Modules.Configuration.Contracts;

/// <param name="Key">The key of the item, or <c>item/part</c> for a part of an item that is still in use.</param>
public sealed record RetiredKey(string Key, string Name);
