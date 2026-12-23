using AnyShop.Common.Domain.Results;

namespace AnyShop.Common.Application.Access;

/// <summary>
/// Says who may run a command or query. Every one has exactly one of these attributes; a test checks it. The check
/// is on the request itself, so it holds no matter how the request arrives.
/// </summary>
[AttributeUsage(AttributeTargets.Class)]
public abstract class AccessAttribute : Attribute
{
    /// <summary>Why the access is refused, or null.</summary>
    public abstract Error? Check(Access access);
}
