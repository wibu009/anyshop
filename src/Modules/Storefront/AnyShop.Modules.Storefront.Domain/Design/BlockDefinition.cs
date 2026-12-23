namespace AnyShop.Modules.Storefront.Domain.Design;

/// <summary>A building block for pages. The page builder offers these and nothing else, so a page never contains code.</summary>
public sealed record BlockDefinition(string Type, string Name, string Description, IReadOnlyList<Field> Fields)
{
    private const string Look = "Look";

    /// <summary>How every block can be placed on the page.</summary>
    private static readonly IReadOnlyList<Field> Shared =
    [
        new ChoiceField("background", "Background", Look, "", "none",
            [new("none", "None"), new("surface", "Panel"), new("accent", "Accent"), new("dark", "Dark"), new("tint", "A tint of the accent")]),
        new ChoiceField("space", "Space above and below", Look, "", "normal", [new("none", "None"), new("small", "Small"), new("normal", "Normal"), new("large", "Large")]),
        new ChoiceField("width", "Width", Look, "", "normal", [new("narrow", "Narrow, for reading"), new("normal", "Normal"), new("full", "The whole screen")]),
    ];

    private static BlockDefinition Block(string type, string name, string description, params Field[] fields) => new(type, name, description, [.. fields, .. Shared]);

    private static TextField Line(string key, string name, int max = 120) => new(key, name, "Content", "", max);

    private static TextField Lines(string key, string name, int max = 2000) => new(key, name, "Content", "Empty lines make paragraphs, lines that start with - make a list, and **stars** make bold text.", max, IsLong: true);

    private static ImageField Image(string key = "image", string name = "Picture") => new(key, name, "Content", "");

    private static LinkField Link(string key = "link", string name = "Leads to") => new(key, name, "Content", "");

    private static ChoiceField Pick(string key, string name, params (string Value, string Name)[] choices) =>
        new(key, name, Look, "", choices[0].Value, [.. choices.Select(c => new Choice(c.Value, c.Name))]);

    private static ListField List(string name, int max, params Field[] fields) => new("items", name, "Content", "", max, fields);

    public static readonly IReadOnlyList<BlockDefinition> All =
    [
        Block("hero", "Opening", "The first thing visitors see.",
            Line("eyebrow", "Small line above", 60), Line("title", "Title"), new TextField("text", "Text", "Content", "", 400, IsLong: true),
            Line("button", "Button", 40), Link(), Line("button2", "Second button", 40), Link("link2", "Second button leads to"), Image(),
            Pick("layout", "Layout", ("right", "Picture right"), ("left", "Picture left"), ("cover", "Text on the picture"), ("center", "Centered, picture below"), ("type", "Only very large text")),
            Pick("height", "Height", ("normal", "Normal"), ("tall", "Tall"), ("screen", "The whole screen"))),
        Block("text", "Text", "A title with paragraphs.",
            Line("title", "Title"), Lines("text", "Text", 6000), Pick("align", "Alignment", ("left", "Left"), ("center", "Centered")),
            Pick("columns", "Columns", ("1", "One"), ("2", "Two"))),
        Block("picture", "Picture", "One large picture.",
            Image(), Line("caption", "Caption", 200), Link(), Pick("shape", "Shape", ("natural", "As it is"), ("wide", "Wide"), ("square", "Square"), ("round", "Round"))),
        Block("split", "Picture and text", "Side by side.",
            Line("title", "Title"), Lines("text", "Text"), Line("button", "Button", 40), Link(), Image(),
            Pick("side", "Picture", ("left", "Left"), ("right", "Right")), Pick("ratio", "Division", ("half", "Half and half"), ("image", "Larger picture"), ("text", "More text"))),
        Block("products", "Products", "Products from the shop, always up to date.",
            Line("title", "Title"), new ProductTypeField("kind", "Kind of product", "Content", ""),
            new ChoiceField("sort", "Which ones", "Content", "", "newest", [new("newest", "The newest"), new("cheapest", "The cheapest"), new("name", "By name")]),
            new NumberField("count", "How many", "Content", "", 8, 2, 24),
            new YesNoField("onlyInStock", "Only what is in stock", "Content", "", true), Line("button", "Link to all of them", 40),
            Pick("layout", "Layout", ("theme", "Like the product list"), ("scroll", "One row to scroll"), ("feature", "One large, the others small"))),
        Block("kinds", "Kinds of products", "Ways into the shop.",
            Line("title", "Title"),
            List("Kinds", 12, new ProductTypeField("kind", "Kind of product", "Content", ""), Line("label", "Name", 60), Image()),
            Pick("layout", "Layout", ("tiles", "Tiles"), ("circles", "Circles"), ("list", "Large words"), ("chips", "Small buttons"))),
        Block("gallery", "Gallery", "Several pictures.",
            Line("title", "Title"), List("Pictures", 24, Image(), Line("caption", "Caption", 120), Link()),
            Pick("layout", "Layout", ("grid", "Grid"), ("masonry", "Different heights"), ("scroll", "One row to scroll")), new NumberField("columns", "Columns", Look, "", 3, 2, 6)),
        Block("points", "Good reasons", "Short points, such as fast delivery.",
            Line("title", "Title"),
            List("Points", 12,
                new ChoiceField("icon", "Sign", "Content", "", "check",
                    [new("check", "Check mark"), new("truck", "Truck"), new("heart", "Heart"), new("star", "Star"), new("shield", "Shield"), new("return", "Return"), new("phone", "Phone"), new("clock", "Clock"), new("gift", "Gift"), new("leaf", "Leaf"), new("tool", "Tool"), new("none", "Number")]),
                Line("title", "Title", 80), new TextField("text", "Text", "Content", "", 300, IsLong: true)),
            Pick("layout", "Layout", ("row", "Beside each other"), ("list", "Below each other"), ("cards", "On cards"))),
        Block("quotes", "What customers say", "Only use words that customers really wrote.",
            Line("title", "Title"), List("Quotes", 12, new TextField("text", "Words", "Content", "", 500, IsLong: true), Line("name", "Name", 80), Line("detail", "Detail", 80), Image()),
            Pick("layout", "Layout", ("cards", "Cards"), ("large", "One large quote"), ("scroll", "One row to scroll"))),
        Block("questions", "Questions and answers", "Answers that open with a click.",
            Line("title", "Title"), List("Questions", 30, Line("question", "Question", 200), Lines("answer", "Answer"))),
        Block("video", "Video", "A film from YouTube or Vimeo. It only loads after a click, so nobody is tracked before.",
            Line("title", "Title"), new VideoField("video", "Address of the video", "Content", ""), Image("poster", "Picture before it plays"), Line("caption", "Caption", 200)),
        Block("call", "Call to action", "One clear next step.",
            Line("title", "Title"), new TextField("text", "Text", "Content", "", 400, IsLong: true), Line("button", "Button", 40), Link(), Image(),
            Pick("layout", "Layout", ("center", "Centered"), ("bar", "One line"), ("card", "A card on the picture"))),
        Block("ticker", "Moving line", "Short words that pass by.",
            List("Words", 12, Line("text", "Words", 60)), Pick("speed", "Speed", ("slow", "Slow"), ("normal", "Normal"), ("fast", "Fast")), Pick("size", "Size", ("small", "Small"), ("large", "Large"))),
        Block("contact", "Contact", "Where and when to find the shop.",
            Line("title", "Title"), new TextField("address", "Address", "Content", "", 300, IsLong: true), new TextField("hours", "Opening hours", "Content", "", 400, IsLong: true),
            Line("phone", "Phone", 30), Line("email", "Email", 120), Link("map", "Link to a map"), Image()),
        Block("divider", "Divider", "Space or a line between two parts.",
            Pick("shape", "Shape", ("line", "Line"), ("space", "Only space"), ("wave", "Wave"), ("zigzag", "Zigzag"), ("dots", "Dots"))),
    ];
}
