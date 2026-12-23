namespace AnyShop.Shared;

public static class RequestIds
{
    /// <summary>The client chooses the ID, so it can repeat a request without creating a second record.</summary>
    public static void Check(InputChecks checks, Guid id) =>
        checks.That(id != Guid.Empty, "id", "The request needs its own ID.");
}
