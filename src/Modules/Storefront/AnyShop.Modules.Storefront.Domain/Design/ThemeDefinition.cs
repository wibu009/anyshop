namespace AnyShop.Modules.Storefront.Domain.Design;

/// <summary>Everything about the look of the web shop that is not the content of a page.</summary>
public static class ThemeDefinition
{
    private static readonly IReadOnlyList<Choice> Fonts =
    [
        new("system", "The font of the device"), new("inter", "Inter, neutral"), new("be-vietnam", "Be Vietnam Pro, friendly"),
        new("manrope", "Manrope, modern"), new("space-grotesk", "Space Grotesk, technical"), new("bricolage", "Bricolage Grotesque, lively"),
        new("archivo", "Archivo, strong"), new("lora", "Lora, bookish"), new("fraunces", "Fraunces, warm and old"),
        new("playfair", "Playfair Display, elegant"), new("source-serif", "Source Serif, serious"), new("jetbrains-mono", "JetBrains Mono, typewriter"),
        new("baloo", "Baloo 2, round"), new("nunito", "Nunito, soft"), new("lexend", "Lexend, very easy to read"),
        new("oswald", "Oswald, narrow"), new("anton", "Anton, like a poster"), new("unbounded", "Unbounded, wide and new"),
        new("chakra-petch", "Chakra Petch, like a machine"), new("bungee", "Bungee, like a neon sign"), new("cormorant", "Cormorant, fine and precious"),
        new("dancing-script", "Dancing Script, handwriting"), new("patrick-hand", "Patrick Hand, a felt pen"),
    ];

    public static readonly IReadOnlyList<Field> Fields =
    [
        new ColorField("page", "Page", "Colors", "The background of every page.", "#fbfaf7"),
        new ColorField("surface", "Panels", "Colors", "Cards, forms and the cart.", "#ffffff"),
        new ColorField("text", "Text", "Colors", "", "#1f1d1a"),
        new ColorField("muted", "Quiet text", "Colors", "Details that matter less.", "#625d54"),
        new ColorField("line", "Lines", "Colors", "Borders and separators.", "#e2ddd2"),
        new ColorField("accent", "Accent", "Colors", "Buttons and links.", "#1d4d4f"),
        new ColorField("onAccent", "Text on the accent", "Colors", "", "#ffffff"),
        new ColorField("highlight", "Highlight", "Colors", "Labels such as \"sold out\", and small marks.", "#b4442b"),
        new ColorField("headerBackground", "Header", "Colors", "", "#fbfaf7"),
        new ColorField("headerText", "Text in the header", "Colors", "", "#1f1d1a"),
        new ColorField("footerBackground", "Footer", "Colors", "", "#1f2a2a"),
        new ColorField("footerText", "Text in the footer", "Colors", "", "#f1eee6"),
        new YesNoField("brightness", "Visitors can switch between light and dark", "Colors", "A button in the header. The other colors are made from the accent, so everything can still be read. Your logo should be readable on both.", true),

        new ChoiceField("headingFont", "Font of headings", "Text", "", "fraunces", Fonts),
        new ChoiceField("bodyFont", "Font of the text", "Text", "", "be-vietnam", Fonts),
        new NumberField("textSize", "Size of the text", "Text", "", 16, 14, 20, 1, "px"),
        new NumberField("headingScale", "Size of headings", "Text", "How much larger each level is than the one below.", 1.28m, 1.1m, 1.6m, 0.02m, "×"),
        new NumberField("headingWeight", "Weight of headings", "Text", "", 600, 300, 900, 100),
        new NumberField("letterSpacing", "Space between letters in headings", "Text", "", -0.01m, -0.05m, 0.2m, 0.01m, "em"),
        new ChoiceField("headingCase", "Letters of headings", "Text", "", "normal", [new("normal", "As written"), new("upper", "Capital letters")]),
        new ChoiceField("headingStyle", "Headings", "Text", "", "plain",
            [new("plain", "Plain"), new("marker", "Marked with a felt pen"), new("outline", "Only the outline"), new("print", "Like two colors printed apart"), new("fade", "From the text color to the accent")]),
        new YesNoField("textTools", "Visitors can make the text larger", "Text", "A button in the header. Good for older people.", false),
        new NumberField("lineHeight", "Space between lines", "Text", "", 1.6m, 1.3m, 2, 0.05m, "×"),

        new NumberField("radius", "Round corners", "Shapes", "", 6, 0, 32, 1, "px"),
        new NumberField("borderWidth", "Thickness of lines", "Shapes", "", 1, 0, 4, 1, "px"),
        new ChoiceField("shadow", "Shadow", "Shapes", "", "none",
            [new("none", "None"), new("soft", "Soft"), new("deep", "Deep"), new("hard", "Hard, like a print"), new("glow", "Glow in the accent color")]),
        new ChoiceField("buttonShape", "Shape of buttons", "Shapes", "", "same", [new("same", "Like everything else"), new("square", "Square"), new("pill", "Pill")]),
        new ChoiceField("buttonStyle", "Style of buttons", "Shapes", "", "solid",
            [new("solid", "Filled"), new("outline", "Outline"), new("underline", "Underlined text"), new("raised", "Raised, like a key"), new("sticker", "A sticker with a hard shadow"), new("glow", "Glowing")]),
        new ChoiceField("pattern", "Pattern of the page", "Shapes", "", "none",
            [new("none", "None"), new("dots", "Dots"), new("grid", "Grid"), new("lines", "Lines"), new("grain", "Paper grain"), new("checks", "Checks, like a tablecloth"), new("waves", "Waves"),
                new("confetti", "Confetti"), new("stars", "Stars")]),
        new ChoiceField("backdrop", "Light on the page", "Shapes", "", "flat",
            [new("flat", "None"), new("glow", "Two soft lights in the accent and the highlight"), new("fade", "A tint of the accent at the top")]),

        new NumberField("pageWidth", "Width of the page", "Layout", "", 1200, 880, 1680, 40, "px"),
        new NumberField("spacing", "Space between parts", "Layout", "", 1, 0.6m, 1.8m, 0.1m, "×"),
        new ChoiceField("header", "Header", "Layout", "", "left",
            [new("left", "Name left, menu beside it"), new("center", "Name in the middle, menu below"), new("split", "Menu left, name in the middle"), new("bar", "Slim bar with a menu button")]),
        new YesNoField("stickyHeader", "The header stays visible", "Layout", "", true),
        new ImageField("logo", "Logo", "Layout", "Instead of the name of the shop."),
        new NumberField("logoHeight", "Height of the logo", "Layout", "", 36, 20, 96, 4, "px"),
        new TextField("announcement", "Announcement", "Layout", "A line above the header, for example about free delivery.", 160),
        new ChoiceField("footer", "Footer", "Layout", "", "columns", [new("columns", "Columns"), new("center", "Centered"), new("minimal", "One line")]),
        new TextField("footerNote", "Text in the footer", "Layout", "For example the address and the tax code.", 500, IsLong: true),

        new ChoiceField("productList", "Product list", "Products", "", "grid",
            [new("grid", "Grid"), new("editorial", "Grid with large first product"), new("rows", "Rows with details"), new("compact", "Dense, many at once")]),
        new NumberField("columns", "Products in a row", "Products", "On a wide screen.", 4, 2, 6),
        new ChoiceField("card", "Product card", "Products", "", "plain",
            [new("plain", "Picture and text"), new("framed", "Framed"), new("panel", "On a panel"), new("overlay", "Text on the picture"), new("ticket", "Like a price tag")]),
        new ChoiceField("cardAlign", "Text on cards", "Products", "", "left", [new("left", "Left"), new("center", "Centered")]),
        new ChoiceField("imageShape", "Shape of pictures", "Products", "", "4/5",
            [new("1/1", "Square"), new("4/5", "Slightly tall"), new("2/3", "Tall, like a book"), new("3/4", "Tall"), new("4/3", "Wide"), new("16/9", "Very wide")]),
        new ChoiceField("imageFit", "Pictures", "Products", "", "cover", [new("cover", "Fill the shape"), new("contain", "Show the whole picture")]),
        new ChoiceField("productPage", "Page of a product", "Products", "", "side",
            [new("side", "Pictures beside the text"), new("reverse", "Text beside the pictures"), new("stage", "Large picture on top"), new("gallery", "All pictures below each other")]),
        new ChoiceField("frame", "Frame of pictures", "Products", "", "none",
            [
                new("none", "None"), new("arch", "Arch"), new("circle", "Circle"), new("blob", "Pebble"), new("cut", "Cut corners"), new("photo", "A photo with tape"),
                new("stamp", "Postage stamp"), new("scallop", "Scalloped edge"),
            ]),
        new YesNoField("crooked", "Cards lie a little crooked", "Products", "As if somebody put them there by hand.", false),
        new ChoiceField("covers", "Products without a picture", "Products", "", "drawn",
            [new("drawn", "A drawn cover in the colors of the shop"), new("letters", "The first letters of the name")]),
        new YesNoField("quickAdd", "Button on cards that puts it into the cart", "Products", "Only for products without a choice, such as a size.", true),
        new YesNoField("showType", "Show the kind of product on cards", "Products", "", true),
        new YesNoField("showStock", "Say when only a few are left", "Products", "Never shows more than what one customer can order.", true),

        new ChoiceField("motion", "Motion", "Motion", "Visitors who asked their device for less motion never see any.", "calm",
            [new("none", "None"), new("calm", "Calm"), new("lively", "Lively")]),
        new ChoiceField("falling", "Something falls from the sky", "Motion", "For a season or a holiday.", "none",
            [
                new("none", "Nothing"), new("snow", "Snow"), new("peach", "Peach blossoms"), new("apricot", "Apricot blossoms"), new("leaves", "Leaves"), new("hearts", "Hearts"),
                new("confetti", "Confetti"), new("bubbles", "Bubbles"),
            ]),
        new ChoiceField("hover", "Products under the pointer", "Motion", "", "zoom",
            [new("none", "Nothing"), new("zoom", "The picture grows"), new("lift", "The card rises"), new("swap", "The second picture appears"), new("tint", "A tint of the accent color"), new("wiggle", "It wiggles")]),
    ];

    /// <summary>Pairs that people have to be able to read.</summary>
    public static readonly IReadOnlyList<(string Text, string Background)> Pairs =
        [("text", "page"), ("text", "surface"), ("muted", "page"), ("muted", "surface"), ("onAccent", "accent"), ("headerText", "headerBackground"), ("footerText", "footerBackground")];
}
