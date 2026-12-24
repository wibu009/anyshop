namespace AnyShop.Modules.Storefront.Domain.Wishes;

/// <summary>One thing that an AI did for a wish, in words for people. They watch it live, and read it later.</summary>
public sealed class WishStep
{
    public const int MostText = 300;

    private WishStep()
    {
    }

    public Guid Id { get; private set; }
    public Guid WishId { get; private set; }
    public DateTimeOffset At { get; private set; }
    public string Text { get; private set; } = null!;

    public static WishStep Create(Guid wishId, string text, DateTimeOffset now) =>
        new() { Id = Guid.CreateVersion7(now), WishId = wishId, At = now, Text = text.Length <= MostText ? text : text[..(MostText - 1)] + "…" };
}
