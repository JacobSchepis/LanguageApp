namespace LanguageApp.Client;

public static class Languages
{
    public const string Both = "both";
    public static readonly string[] All = ["bn", "zh"];

    public static string Name(string language) => language switch { "bn" => "Bangla", "zh" => "Mandarin", "en" => "English", _ => "Bangla and Mandarin" };
    /// <summary>For the HTML lang attribute, which picks the right font and glyphs.</summary>
    public static string Tag(string language) => language == "zh" ? "zh-CN" : language;
}
