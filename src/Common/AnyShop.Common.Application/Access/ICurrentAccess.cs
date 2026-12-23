namespace AnyShop.Common.Application.Access;

public interface ICurrentAccess
{
    /// <summary>The access of the account behind the current request.</summary>
    Access Get();

    /// <summary>The same, or null for a visitor without an account.</summary>
    Access? Find();
}
