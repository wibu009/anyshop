namespace AnyShop.Common.Domain.Results;

/// <summary>Why a request was refused. The presentation layer decides which HTTP status that is.</summary>
public enum ErrorType
{
    Conflict,
    NotFound,
    Invalid,
    Forbidden,
}
