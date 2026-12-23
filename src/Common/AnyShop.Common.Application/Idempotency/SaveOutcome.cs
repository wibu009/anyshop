namespace AnyShop.Common.Application.Idempotency;

public enum SaveOutcome
{
    Created,

    /// <summary>The request repeated an earlier one, so nothing new was saved.</summary>
    AlreadySaved,
}
