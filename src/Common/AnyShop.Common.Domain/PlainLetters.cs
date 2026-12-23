using System.Collections.Frozen;

namespace AnyShop.Common.Domain;

/// <summary>
/// Writes accented Latin letters, including all Vietnamese ones, with plain A to Z. The application runs without
/// the operating system's language data, so <see cref="string.Normalize()"/> cannot do this.
/// </summary>
public static class PlainLetters
{
    private static readonly FrozenDictionary<char, char> Plain = new[]
    {
        "AÀÁẢÃẠĂẰẮẲẴẶÂẦẤẨẪẬÄÅĀĄ", "CÇĆČ", "DĐĎ", "EÈÉẺẼẸÊỀẾỂỄỆËĒĘĚ", "GĞ", "IÌÍỈĨỊÎÏĪİ", "LŁĽ", "NÑŃŇ", "OÒÓỎÕỌÔỒỐỔỖỘƠỜỚỞỠỢÖØŌŐ", "RŘ",
        "SŚŠŞȘ", "TŤȚŢ", "UÙÚỦŨỤƯỪỨỬỮỰÛÜŪŮŰ", "YỲÝỶỸỴŸ", "ZŹŻŽ",
    }.SelectMany(group => group.Skip(1).Select(letter => (letter, group[0]))).ToFrozenDictionary(p => p.letter, p => p.Item2);

    /// <summary>Capital letters A to Z and digits only. Everything that has no plain form is left out.</summary>
    public static string ToCode(string text) =>
        new([.. text.Select(char.ToUpperInvariant).Select(c => Plain.GetValueOrDefault(c, c)).Where(char.IsAsciiLetterOrDigit)]);
}
