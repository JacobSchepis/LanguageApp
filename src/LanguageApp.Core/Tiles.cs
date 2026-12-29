using System.Text;

namespace LanguageApp.Core;

public sealed record Tile(string Text, string Sound = "");

/// <summary>Cuts a sentence into the word tiles a learner puts in order.</summary>
public static class Tiles
{
    public static List<Tile> Cut(string text, string sound, string language)
    {
        if (language == "zh") return CutChinese(text, sound);
        var words = Words(language == "en" ? Marking.WithoutBrackets(text) : text);
        if (language == "en")
        {
            // A capital letter would give away the first word.
            if (words.Count > 0 && words[0] != "I" && !words[0].StartsWith("I'")) words[0] = char.ToLowerInvariant(words[0][0]) + words[0][1..];
            return [.. words.Select(w => new Tile(w))];
        }
        var sounds = Words(sound);
        return [.. words.Select((w, i) => new Tile(w, sounds.Count == words.Count ? sounds[i] : ""))];
    }

    /// <summary>
    /// Chinese is written without spaces, but pinyin has them between words, and each syllable stands for one character.
    /// </summary>
    static List<Tile> CutChinese(string text, string sound)
    {
        var characters = string.Concat(text.Where(c => !char.IsPunctuation(c) && !char.IsWhiteSpace(c)));
        List<Tile> tiles = [];
        var at = 0;
        foreach (var word in Words(sound))
        {
            var length = Syllables(word);
            if (word.EndsWith('r') && at + length < characters.Length && characters[at + length] == '儿') length++;     // nǎr is 哪儿
            if (length == 0 || at + length > characters.Length) { at = -1; break; }
            tiles.Add(new(characters.Substring(at, length), word));
            at += length;
        }
        return at == characters.Length ? tiles : [.. characters.Select(c => new Tile(c.ToString()))];
    }

    static int Syllables(string pinyin)
    {
        var (count, inVowel) = (0, false);
        foreach (var c in pinyin.Normalize(NormalizationForm.FormD).ToLowerInvariant().Where(c => c is < '\u0300' or > '\u036f'))
        {
            var vowel = "aeiou".Contains(c);
            if (vowel && !inVowel) count++;
            inVowel = vowel;
        }
        return count;
    }

    static List<string> Words(string s) =>
        [.. s.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(w => Trim(w)).Where(w => w != "")];

    static string Trim(string w)
    {
        var (a, b) = (0, w.Length);
        while (a < b && char.IsPunctuation(w[a])) a++;
        while (b > a && char.IsPunctuation(w[b - 1])) b--;
        return w[a..b];
    }
}
