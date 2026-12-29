using LanguageApp.Core;

namespace LanguageApp.Client;

public static class Languages
{
    public static readonly string[] All = Card.Languages;

    public static string Name(string language) => language switch { "bn" => "Bangla", "hi" => "Hindi", "zh" => "Mandarin", _ => "English" };
    /// <summary>The language's name for itself.</summary>
    public static string OwnName(string language) => language switch { "bn" => "বাংলা", "hi" => "हिन्दी", "zh" => "中文", _ => "English" };
    public static string Finished(string language) => language switch { "bn" => "শেষ", "hi" => "समाप्त", _ => "完成" };
    /// <summary>What can be typed as an answer.</summary>
    public static string Hint(string language) => language switch { "bn" => "Bangla or romanised", "hi" => "Hindi or romanised", "zh" => "Characters or pinyin", _ => "English" };
    public static string SoundName(string language) => language == "zh" ? "pinyin" : "phonetics";

    /// <summary>"Bangla", "Bangla and Hindi" or "Bangla, Hindi and Mandarin".</summary>
    public static string Names(IReadOnlyList<string> languages) =>
        languages.Count == 1 ? Name(languages[0]) : $"{string.Join(", ", languages.SkipLast(1).Select(Name))} and {Name(languages[^1])}";

    /// <summary>Whether an answer was typed in Latin letters: pinyin or phonetics.</summary>
    public static bool IsRomanised(string answer) => answer.Any(char.IsAsciiLetter);
    /// <summary>For the HTML lang attribute, which picks the right font and glyphs.</summary>
    public static string Tag(string language) => language == "zh" ? "zh-CN" : language;
}
