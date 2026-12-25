namespace AnyShop.Modules.Storefront.Domain.Design;

/// <summary>A building block for pages. The page builder offers these and nothing else, so a page never contains code.</summary>
public sealed record BlockDefinition(string Type, string Name, string Description, IReadOnlyList<Field> Fields)
{
    private const string Look = "Look";
    private const string Effects = "Effects";

    /// <summary>How every block can be placed on the page.</summary>
    private static readonly IReadOnlyList<Field> Shared =
    [
        new ChoiceField("background", "Background", Look, "", "none",
            [new("none", "None"), new("surface", "Panel"), new("accent", "Accent"), new("dark", "Dark"), new("tint", "A tint of the accent"), new("own", "An own color"), new("fade", "From one color to another"), new("picture", "A picture")]),
        new ColorField("color", "Color of the background", Look, "The text on it becomes dark or light by itself.", "#f3d9b1") { OnlyIf = new("background", ["own", "fade"]) },
        new ColorField("color2", "Second color", Look, "", "#f0a58f") { OnlyIf = new("background", ["fade"]) },
        new ImageField("backdrop", "Picture behind", Look, "It gets a little darker, so the text stays readable.") { OnlyIf = new("background", ["picture"]) },
        new ChoiceField("space", "Space above and below", Look, "", "normal", [new("none", "None"), new("small", "Small"), new("normal", "Normal"), new("large", "Large")]),
        new ChoiceField("width", "Width", Look, "", "normal", [new("narrow", "Narrow, for reading"), new("normal", "Normal"), new("full", "The whole screen")]),
        new ChoiceField("titleStyle", "Style of the title", Effects, "", "theme",
            [new("theme", "Like everywhere"), new("huge", "Huge"), new("marker", "Marked with a felt pen"), new("outline", "Only the outline"), new("sticker", "A crooked sticker"), new("small", "Small")]),
        new ChoiceField("edge", "Lower edge", Effects, "Only visible with a background.", "straight",
            [new("straight", "Straight"), new("wave", "Wave"), new("slant", "Slanted"), new("zigzag", "Zigzag"), new("curve", "Curve"), new("torn", "Torn paper")]),
        new ChoiceField("enter", "How it appears", Effects, "While people scroll. Never for visitors who asked for less motion.", "theme",
            [new("theme", "Like everywhere"), new("rise", "Rises"), new("slide", "Comes from the side"), new("zoom", "Grows"), new("turn", "Turns into place")]),
        new ChoiceField("device", "Shown on", Effects, "", "all", [new("all", "Everything"), new("phone", "Only phones"), new("wide", "Only larger screens")]),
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
            Pick("layout", "Layout", ("right", "Picture right"), ("left", "Picture left"), ("cover", "Text on the picture"), ("center", "Centered, picture below"), ("window", "In a colored window"), ("poster", "A huge title, the picture below"), ("type", "Only very large text")),
            new YesNoField("showProducts", "Show products if there is no picture", "Content", "The newest ones that are in stock.", true),
            new ProductTypeField("kind", "Kind of these products", "Content", "Empty for all of them."),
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
            new YesNoField("onlyInStock", "Only what is in stock", "Content", "", true),
            new YesNoField("onlyOnSale", "Only what is cheaper now", "Content", "During an event with lower prices. Without one, the block does not show up.", false), Line("button", "Link to all of them", 40),
            Pick("layout", "Layout", ("theme", "Like the product list"), ("scroll", "One row to scroll"), ("feature", "One large, the others small"))),
        Block("kinds", "Kinds of products", "Ways into the shop.",
            Line("title", "Title"),
            Pick("show", "What", ("kinds", "Kinds of products"), ("categories", "Categories of the shop")),
            new ListField("items", "Kinds", "Content", "Without any, all kinds of the shop are shown.", 12, [new ProductTypeField("kind", "Kind of product", "Content", ""), Line("label", "Name", 60), Image()]),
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
        Block("collage", "Free canvas", "Put pictures, words and stickers anywhere, and drag them in the preview. It keeps its shape on every screen.",
            List("Pieces", 24,
                new ChoiceField("what", "What", "Content", "", "words", [new("words", "Words"), new("picture", "Picture"), new("button", "Button"), new("sticker", "Round sticker"), new("shape", "Shape")]),
                new TextField("text", "Words", "Content", "", 200, IsLong: true) { OnlyIf = new("what", ["words", "button", "sticker"]) },
                Image() with { OnlyIf = new("what", ["picture"]) }, Link() with { OnlyIf = new("what", ["picture", "button", "sticker"]) },
                new ChoiceField("shape", "Shape", "Content", "", "square",
                    [new("square", "Square"), new("round", "Round"), new("arch", "Arch"), new("blob", "Pebble"), new("photo", "Photo with tape"), new("star", "Star"), new("heart", "Heart"), new("wave", "Wavy line")])
                    { OnlyIf = new("what", ["picture", "shape"]) },
                new ChoiceField("font", "Letters", "Content", "", "heading", [new("heading", "Like headings"), new("body", "Like the text")]) { OnlyIf = new("what", ["words"]) },
                new ChoiceField("tone", "Color", "Content", "", "text",
                    [new("text", "Text"), new("accent", "Accent"), new("highlight", "Highlight"), new("surface", "Panel"), new("page", "Page")]) { OnlyIf = new("what", ["words", "sticker", "shape"]) },
                new NumberField("x", "From the left", "Content", "", 10, -20, 100, 0.5m, "%"), new NumberField("y", "From the top", "Content", "", 10, -20, 100, 0.5m, "%"),
                new NumberField("width", "Width", "Content", "", 30, 4, 120, 0.5m, "%"),
                new NumberField("size", "Size of the words", "Content", "", 4, 1, 24, 0.25m) { OnlyIf = new("what", ["words", "button", "sticker"]) },
                new NumberField("turn", "Turned", "Content", "", 0, -180, 180, 1, "°")),
            Pick("ratio", "Shape", ("2/1", "Wide"), ("3/1", "Very wide"), ("3/2", "Normal"), ("1/1", "Square"), ("4/5", "Tall"))),
        Block("spots", "Picture with products", "Points on a picture that lead to what it shows, such as every piece of an outfit or a room.",
            Line("title", "Title"), Image(),
            List("Points", 12, Line("label", "Name", 80), Line("detail", "Detail, such as the price", 80), Link(),
                new NumberField("x", "From the left", "Content", "", 50, 0, 100, 0.5m, "%"), new NumberField("y", "From the top", "Content", "", 50, 0, 100, 0.5m, "%")),
            Pick("side", "List of the products", ("right", "Right"), ("left", "Left"), ("none", "Only on the picture"))),
        Block("compare", "Before and after", "Two pictures and a line that visitors move.",
            Line("title", "Title"), Image("before", "Before"), Image("after", "After"), Line("beforeName", "Name of the first", 40), Line("afterName", "Name of the second", 40)),
        Block("countdown", "Countdown", "Until a sale ends or something new arrives. It disappears by itself when the time is over.",
            Line("title", "Title"), new MomentField("until", "Until", "Content", "Empty: until the event ends that is going on."), new TextField("text", "Text", "Content", "", 300, IsLong: true), Line("button", "Button", 40), Link(),
            Pick("layout", "Layout", ("numbers", "Large numbers"), ("cards", "Cards that turn"), ("line", "One line"))),
        Block("prices", "Price list", "For what is not in the shop as a product, such as a repair, a haircut or today's lunch.",
            Line("title", "Title"), new TextField("text", "Text", "Content", "", 300, IsLong: true),
            List("Entries", 60, Line("name", "Name", 80), Line("price", "Price", 30), new TextField("detail", "Detail", "Content", "", 200), new YesNoField("isGroup", "This is the name of a group", "Content", "", false)),
            Pick("layout", "Layout", ("dots", "Dotted lines"), ("board", "Like a chalkboard"), ("cards", "Cards")), Pick("columns", "Columns", ("1", "One"), ("2", "Two"))),
        Block("steps", "Steps", "How something works, one after the other.",
            Line("title", "Title"), List("Steps", 10, Line("title", "Title", 80), new TextField("text", "Text", "Content", "", 300, IsLong: true), Image()),
            Pick("layout", "Layout", ("line", "Along a line"), ("big", "Very large numbers"), ("zigzag", "Left and right"))),
        Block("word", "Giant word", "One word as wide as the screen.",
            Line("text", "Word", 40), Pick("fill", "Letters", ("text", "Text color"), ("accent", "Accent"), ("outline", "Outline"), ("picture", "Filled with a picture")),
            Image() with { OnlyIf = new("fill", ["picture"]) }, Link()),
        Block("contact", "Contact", "Where and when to find the shop.",
            Line("title", "Title"), new TextField("address", "Address", "Content", "", 300, IsLong: true), new TextField("hours", "Opening hours", "Content", "", 400, IsLong: true),
            Line("phone", "Phone", 30), Line("email", "Email", 120), Link("map", "Link to a map"), Image()),
        Block("divider", "Divider", "Space or a line between two parts.",
            Pick("shape", "Shape", ("line", "Line"), ("space", "Only space"), ("wave", "Wave"), ("zigzag", "Zigzag"), ("dots", "Dots"))),
    ];
}
