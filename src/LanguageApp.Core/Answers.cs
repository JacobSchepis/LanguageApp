using System.Text;
using System.Text.RegularExpressions;

namespace LanguageApp.Core;

/// <summary>Reduces typed answers to what matters, so that they can be compared.</summary>
public static partial class Answers
{
    /// <summary>Lower case, with no spaces, punctuation or tone marks.</summary>
    public static string Flatten(string s) => Squash(WithoutTones(s));

    /// <summary>What two answers in a language have in common when they are the same answer.</summary>
    public static string Key(string s, string language) =>
        language == "hi" ? string.Concat(s.Split([' ', '-']).Select(w => Hindi(Flatten(w)))) : Flatten(s);

    /// <summary>ṛ (ड़) sounds between r and d, and people type either.</summary>
    public static string[] Spellings(string s) => s.Contains('ṛ') ? [s, s.Replace('ṛ', 'ḍ')] : [s];

    /// <summary>Whether a search finds a card: by its English, its script, or how it is said, however that is spelled. An empty search finds everything.</summary>
    public static bool Finds(string search, Card card)
    {
        var text = search.Trim();
        if (text == "" || card.Word.Contains(text) || card.English.Contains(text, StringComparison.OrdinalIgnoreCase)) return true;
        var key = Key(text, card.Language);
        return key != "" && Spellings(card.Pronunciation).Append(card.Word).Any(s => Key(s, card.Language).Contains(key));
    }

    static string Squash(string s) =>
        string.Concat(s.Normalize(NormalizationForm.FormC).ToLowerInvariant().Where(c => !char.IsWhiteSpace(c) && !char.IsPunctuation(c)));

    /// <summary>Drops the Latin accents only: Bangla and Hindi vowel signs are combining marks too, and matter.</summary>
    static string WithoutTones(string s) =>
        string.Concat(s.Normalize(NormalizationForm.FormD).Where(c => c is < '\u0300' or > '\u036f'));

    /// <summary>
    /// One Hindi word. Its script allows some spellings side by side, such as हिन्दी and हिंदी, and there is no one way to write it
    /// in Latin letters: "aap" and "ap", or "woh", "voh" and "vo", are the same word.
    /// </summary>
    static string Hindi(string word)
    {
        if (!word.Any(char.IsAsciiLetter)) return HalfNasal().Replace(BorrowedDot().Replace(word, ""), "\u0902").Replace('\u0901', '\u0902');
        foreach (var (from, to) in new[] { ("w", "v"), ("ee", "i"), ("oo", "u"), ("ph", "f"), ("z", "j"), ("iye", "ie"), ("chh", "ch"), ("chch", "ch") }) word = word.Replace(from, to);
        word = Doubled().Replace(word, "$1");
        if (word.EndsWith('y')) word = word[..^1] + "i";     // chay, chai
        return word switch
        {
            "voh" or "vah" => "vo", "yeh" or "yah" => "ye", "mein" => "men", "mai" => "main", "nahin" => "nahi",
            "hu" => "hun", "ha" => "han", "bohot" or "bahot" => "bahut", _ => word
        };
    }

    /// <summary>The dot in ज़ or फ़, which many people leave out. The one in ड़ makes another letter, so it stays.</summary>
    [GeneratedRegex("(?<=[कखगजफ])\u093c")] private static partial Regex BorrowedDot();
    [GeneratedRegex("[ङञणनम]\u094d(?=[क-घच-झट-ढत-धप-भ])")] private static partial Regex HalfNasal();
    [GeneratedRegex(@"(.)\1+")] private static partial Regex Doubled();
}
