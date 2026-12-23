namespace AnyShop.Common.Application.Access;

public interface ICurrentAccess
{
    /// <summary>The access of the account behind the current request.</summary>
    Access Get();
}
