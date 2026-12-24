using System.Text;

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

    /// <summary>The AI in the server that began with the wish in this step. This is what its limit for a day counts.</summary>
    public Guid? BegunBy { get; private set; }

    public static WishStep Create(Guid wishId, string text, DateTimeOffset now, Guid? begunBy = null) =>
        new() { Id = Guid.CreateVersion7(now), WishId = wishId, At = now, Text = Clean(text), BegunBy = begunBy };

    /// <summary>A part can come from an AI, so nothing in it may keep the step from being saved.</summary>
    private static string Clean(string text)
    {
        var plain = string.Concat(text.EnumerateRunes().Select(r => Rune.IsControl(r) ? " " : r.ToString()));
        var most = MostText - 1;
        return plain.Length <= MostText ? plain : plain[..(char.IsHighSurrogate(plain[most - 1]) ? most - 1 : most)] + "…";
    }
}
