using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using AnyShop.Common.Domain;

namespace AnyShop.Modules.Storefront.Domain.Design;

/// <summary>
/// One thing that people can design, such as the color of buttons or the picture of a page. The same definition checks
/// a draft, writes the schema for AI assistants, explains the change to the person who approves it, and makes the
/// input on the screen. So a new choice is added in one place.
/// </summary>
/// <param name="Group">Fields of one group are shown together.</param>
public abstract record Field(string Key, string Name, string Group, string Description)
{
    /// <summary>The kind of input on the screen.</summary>
    public abstract string Kind { get; }

    /// <summary>The input is only shown while another field has one of these values. The value itself is always allowed.</summary>
    public Condition? OnlyIf { get; init; }

    public abstract JsonNode Default { get; }

    /// <summary>What a value must be, for people and AI assistants.</summary>
    public abstract string Requirement { get; }

    public abstract JsonObject Schema { get; }

    public abstract bool Accepts(JsonNode? value);

    protected static string? Text(JsonNode? value) => value is JsonValue v && v.TryGetValue(out string? text) ? text : null;
}

/// <summary>One of a few choices.</summary>
/// <param name="Choices">The value and its name for people.</param>
public sealed record ChoiceField(string Key, string Name, string Group, string Description, string DefaultValue, IReadOnlyList<Choice> Choices)
    : Field(Key, Name, Group, Description)
{
    public override string Kind => "Choice";
    public override JsonNode Default => DefaultValue;
    public override string Requirement => $"one of: {string.Join(", ", Choices.Select(c => c.Value))}";
    public override JsonObject Schema => new() { ["enum"] = new JsonArray([.. Choices.Select(c => (JsonNode)c.Value)]) };

    public override bool Accepts(JsonNode? value) => Text(value) is { } text && Choices.Any(c => c.Value == text);
}

public sealed record Choice(string Value, string Name);

/// <summary>Another field has one of these values.</summary>
public sealed record Condition(string Field, IReadOnlyList<string> Values);

public sealed partial record ColorField(string Key, string Name, string Group, string Description, string DefaultValue) : Field(Key, Name, Group, Description)
{
    public override string Kind => "Color";
    public override JsonNode Default => DefaultValue;
    public override string Requirement => "a color such as #1a2b3c";
    public override JsonObject Schema => new() { ["type"] = "string", ["pattern"] = "^#[0-9a-f]{6}$" };

    public override bool Accepts(JsonNode? value) => Text(value) is { } text && Pattern().IsMatch(text);

    [GeneratedRegex(@"\A#[0-9a-f]{6}\z")]
    private static partial Regex Pattern();
}

/// <summary>A number on a scale.</summary>
public sealed record NumberField(
    string Key, string Name, string Group, string Description, decimal DefaultValue, decimal Min, decimal Max, decimal Step = 1, string Unit = "")
    : Field(Key, Name, Group, Description)
{
    public override string Kind => "Number";
    public override JsonNode Default => DefaultValue;
    public override string Requirement => $"a number from {DecimalText.Format(Min)} to {DecimalText.Format(Max)} in steps of {DecimalText.Format(Step)}";
    public override JsonObject Schema => new() { ["type"] = "number", ["minimum"] = Min, ["maximum"] = Max, ["multipleOf"] = Step };

    public override bool Accepts(JsonNode? value) =>
        value is JsonValue v && v.TryGetValue(out decimal number) && number >= Min && number <= Max && (number - Min) % Step == 0;
}

public sealed record YesNoField(string Key, string Name, string Group, string Description, bool DefaultValue) : Field(Key, Name, Group, Description)
{
    public override string Kind => "YesNo";
    public override JsonNode Default => DefaultValue;
    public override string Requirement => "true or false";
    public override JsonObject Schema => new() { ["type"] = "boolean" };

    public override bool Accepts(JsonNode? value) => value?.GetValueKind() is JsonValueKind.True or JsonValueKind.False;
}

/// <summary>Plain text. It is never read as HTML.</summary>
/// <param name="IsLong">Several lines.</param>
public sealed record TextField(string Key, string Name, string Group, string Description, int MaxLength, bool IsLong = false, string DefaultValue = "")
    : Field(Key, Name, Group, Description)
{
    public override string Kind => IsLong ? "LongText" : "Text";
    public override JsonNode Default => DefaultValue;
    public override string Requirement => $"text of at most {MaxLength} characters";
    public override JsonObject Schema => new() { ["type"] = "string", ["maxLength"] = MaxLength };

    public override bool Accepts(JsonNode? value) => Text(value) is { } text && text.Length <= MaxLength && !text.Contains('\0');
}

/// <summary>Where a click leads: a page of the shop, or a safe address. Never a script.</summary>
public sealed record LinkField(string Key, string Name, string Group, string Description, string DefaultValue = "") : Field(Key, Name, Group, Description)
{
    private static readonly string[] Schemes = ["https", "mailto", "tel"];

    public override string Kind => "Link";
    public override JsonNode Default => DefaultValue;
    public override string Requirement => "empty, a page of the shop such as /products, or an address with https:, mailto: or tel:";
    public override JsonObject Schema => new() { ["type"] = "string", ["maxLength"] = 500, ["description"] = Requirement };

    public override bool Accepts(JsonNode? value) => Text(value) is { } text && IsSafe(text);

    public static bool IsSafe(string link) =>
        link.Length <= 500 && !link.Any(c => char.IsControl(c) || char.IsWhiteSpace(c) || c == '\\')
        && (link.Length == 0 || (link[0] == '/' && !link.StartsWith("//", StringComparison.Ordinal))
            || (Uri.TryCreate(link, UriKind.Absolute, out var uri) && Schemes.Contains(uri.Scheme)));
}

/// <summary>A picture from the library of the shop.</summary>
public sealed record ImageField(string Key, string Name, string Group, string Description) : Field(Key, Name, Group, Description)
{
    public override string Kind => "Image";
    public override JsonNode Default => "";
    public override string Requirement => "empty, or the ID of a picture in the media library";
    public override JsonObject Schema => new() { ["type"] = "string", ["description"] = Requirement };

    public override bool Accepts(JsonNode? value) => Text(value) is { } text && (text.Length == 0 || Guid.TryParseExact(text, "D", out _));
}

/// <summary>A film on YouTube or Vimeo. Other addresses cannot run anything inside the shop.</summary>
public sealed partial record VideoField(string Key, string Name, string Group, string Description) : Field(Key, Name, Group, Description)
{
    public override string Kind => "Video";
    public override JsonNode Default => "";
    public override string Requirement => "empty, or the address of a video on YouTube or Vimeo";
    public override JsonObject Schema => new() { ["type"] = "string", ["description"] = Requirement };

    public override bool Accepts(JsonNode? value) => Text(value) is { } text && (text.Length == 0 || Pattern().IsMatch(text));

    [GeneratedRegex(@"\Ahttps://(www\.youtube\.com/watch\?v=[\w-]{6,20}|youtu\.be/[\w-]{6,20}|vimeo\.com/\d{4,12})\z", RegexOptions.ECMAScript)]
    private static partial Regex Pattern();
}

/// <summary>A moment, such as the end of a sale. Visitors all over the world see it at the same time.</summary>
public sealed record MomentField(string Key, string Name, string Group, string Description) : Field(Key, Name, Group, Description)
{
    public const string Format = "yyyy-MM-dd'T'HH:mm:ss'Z'";

    public override string Kind => "Moment";
    public override JsonNode Default => "";
    public override string Requirement => "empty, or a moment in UTC such as 2027-01-31T17:00:00Z";
    public override JsonObject Schema => new() { ["type"] = "string", ["description"] = Requirement };

    public override bool Accepts(JsonNode? value) =>
        Text(value) is { } text && (text.Length == 0 || DateTime.TryParseExact(text, Format, CultureInfo.InvariantCulture, DateTimeStyles.None, out _));
}

/// <summary>The key of a product type, to show its products.</summary>
public sealed record ProductTypeField(string Key, string Name, string Group, string Description) : Field(Key, Name, Group, Description)
{
    public override string Kind => "ProductType";
    public override JsonNode Default => "";
    public override string Requirement => "empty for all products, or the key of a product type";
    public override JsonObject Schema => new() { ["type"] = "string", ["pattern"] = "^[a-z0-9-]{0,50}$", ["description"] = Requirement };

    public override bool Accepts(JsonNode? value) => Text(value) is { } text && (text.Length == 0 || (text.Length <= 50 && text.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '-')));
}

/// <summary>One product of the catalog.</summary>
public sealed record ProductField(string Key, string Name, string Group, string Description) : Field(Key, Name, Group, Description)
{
    public override string Kind => "Product";
    public override JsonNode Default => "";
    public override string Requirement => "empty, or the ID of a product";
    public override JsonObject Schema => new() { ["type"] = "string", ["description"] = Requirement };

    public override bool Accepts(JsonNode? value) => Text(value) is { } text && (text.Length == 0 || Guid.TryParseExact(text, "D", out _));
}

/// <summary>Several things of the same kind, such as the pictures of a gallery.</summary>
public sealed record ListField(string Key, string Name, string Group, string Description, int MaxItems, IReadOnlyList<Field> Fields)
    : Field(Key, Name, Group, Description)
{
    public override string Kind => "List";
    public override JsonNode Default => new JsonArray();
    public override string Requirement => $"a list of at most {MaxItems} items";
    public override JsonObject Schema => new()
    {
        ["type"] = "array", ["maxItems"] = MaxItems, ["items"] = FieldSet.SchemaOf(Fields),
    };

    /// <summary>The items themselves are checked by <see cref="FieldSet"/>, which can say which one is wrong.</summary>
    public override bool Accepts(JsonNode? value) => value is JsonArray list && list.Count <= MaxItems && list.All(i => i is JsonObject);
}
