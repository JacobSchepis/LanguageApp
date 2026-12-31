using System.Text.RegularExpressions;

namespace LanguageApp.Core;

public enum Mark { Wrong, Slip, Right }

/// <summary>Every answer that counts as right for one question, and how strictly to compare.</summary>
/// <param name="Language">"en" or one of Card.Languages: the language of the answer.</param>
/// <param name="Reading">The answer is how a word is said. Tones may be left out, but other slips change the sound, so they are not let through.</param>
/// <param name="AnyGender">Take 他 and 她 as the same, when the question does not say which.</param>
/// <param name="Exact">For choosing between letters, where a dot or a line makes the difference.</param>
public sealed partial record Marking(string Language, IReadOnlyList<string> Accepted, bool AnyGender = false, bool Reading = false, bool Exact = false)
{
    /// <summary>Slip means right but for a small spelling mistake in a longer word.</summary>
    public Mark Check(string given)
    {
        if (Exact) return Accepted.Contains(given) ? Mark.Right : Mark.Wrong;
        var mine = Key(given);
        if (mine == "") return Mark.Wrong;
        if (Accepted.Any(a => Key(a) == mine)) return Mark.Right;
        if (Reading) return Mark.Wrong;
        var words = Spelled(given);
        return words.Length > 0 && Accepted.Any(a => Close(words, Spelled(a))) ? Mark.Slip : Mark.Wrong;
    }

    string Key(string s)
    {
        if (Language == "en") return string.Concat(English(s));
        var key = Answers.Key(s, Language).Replace("chh", "ch");
        if (Reading && Language == "bn") return Loosen(key);
        return AnyGender ? key.Replace('她', '他') : key;
    }

    /// <summary>There is no one way to spell Bangla in Latin letters, so common ways of writing the same sound count as equal.</summary>
    static string Loosen(string s)
    {
        foreach (var (from, to) in new[] { ("sh", "s"), ("ee", "i"), ("oo", "u"), ("ph", "f"), ("z", "j"), ("v", "bh"), ("w", "o"), ("y", "i"), ("chch", "ch") }) s = s.Replace(from, to);
        return Doubled().Replace(s, "$1");
    }

    [GeneratedRegex(@"(.)\1+")] private static partial Regex Doubled();

    /// <summary>The words, if they are in Latin letters. Script has to be exact.</summary>
    string[] Spelled(string s) =>
        Language == "en" ? English(s)
        : s.Any(c => c is >= '\u0900' and <= '\u09ff' or >= '\u4e00' and <= '\u9fff') ? []
        : [.. s.Split(' ').Select(w => Answers.Key(w, Language)).Where(w => w != "")];

    /// <summary>The last letter of a Hindi word is its ending: larka is a boy and larki a girl, so that is no slip.</summary>
    bool Close(string[] a, string[] b) =>
        a.Length == b.Length && a.Zip(b).All(p => p.First == p.Second || (Language != "hi" || p.First[^1] == p.Second[^1]) && Math.Min(p.First.Length, p.Second.Length) >= 5 && OneEditApart(p.First, p.Second));

    /// <summary>One letter wrong, missing or extra, or two neighbours swapped.</summary>
    static bool OneEditApart(string a, string b)
    {
        if (a.Length > b.Length) (a, b) = (b, a);
        if (b.Length - a.Length > 1) return false;
        var i = 0;
        while (i < a.Length && a[i] == b[i]) i++;
        if (a.Length != b.Length) return a[i..] == b[(i + 1)..];
        return a[(i + 1)..] == b[(i + 1)..]
            || i + 1 < a.Length && a[i] == b[i + 1] && a[i + 1] == b[i] && a[(i + 2)..] == b[(i + 2)..];
    }

    static readonly (string Short, string Long)[] Contractions =
        [("can't", "can not"), ("cannot", "can not"), ("won't", "will not"), ("let's", "let us"), ("n't", " not"), ("'m", " am"), ("'re", " are"), ("'ll", " will"), ("'ve", " have"), ("'d", " would"), ("'s", " is")];

    /// <summary>The same, typed without the apostrophe. Words that mean something else without it, such as "well", are left out.</summary>
    static readonly Dictionary<string, string[]> Bare = new()
    {
        ["dont"] = ["do", "not"], ["doesnt"] = ["does", "not"], ["didnt"] = ["did", "not"], ["cant"] = ["can", "not"], ["wont"] = ["will", "not"],
        ["isnt"] = ["is", "not"], ["arent"] = ["are", "not"], ["havent"] = ["have", "not"], ["hasnt"] = ["has", "not"], ["im"] = ["i", "am"], ["ive"] = ["i", "have"],
        ["youre"] = ["you", "are"], ["theyre"] = ["they", "are"], ["lets"] = ["let", "us"], ["its"] = ["it", "is"], ["whats"] = ["what", "is"], ["wheres"] = ["where", "is"]
    };

    static string[] English(string s)
    {
        s = WithoutBrackets(s).ToLowerInvariant().Replace('’', '\'');
        foreach (var (from, to) in Contractions) s = s.Replace(from, to);
        var words = Regex.Split(s, @"[\s\p{P}]+").Where(w => w is not ("" or "a" or "an" or "the")).SelectMany(w => Bare.GetValueOrDefault(w, [w])).ToArray();
        return words is ["to", _, ..] ? words[1..] : words;
    }

    public static string WithoutBrackets(string s) => Brackets().Replace(s, "").Trim();

    /// <summary>The ways to give a card's English: each part of "he, she", and either half of "He/She".</summary>
    public static IEnumerable<string> EnglishOf(Card card)
    {
        var whole = WithoutBrackets(card.English);
        IEnumerable<string> ways = card.Kind == CardKind.Word ? whole.Split(", ").Append(whole) : [whole];
        return ways.Concat(Lines(card.AcceptedEnglish)).SelectMany(Halves);
    }

    public static IEnumerable<string> WaysToWrite(Card card) =>
        new[] { card.Word, card.Pronunciation }.Concat(Lines(card.Accepted)).Where(s => s != "").SelectMany(Answers.Spellings);

    static IEnumerable<string> Halves(string s) =>
        !Slashed().IsMatch(s) ? [s] : [s, Slashed().Replace(s, "$1"), Slashed().Replace(s, "$2")];

    public static string[] Lines(string s) => s.Split('\n', StringSplitOptions.RemoveEmptyEntries);

    [GeneratedRegex(@"\s*\([^)]*\)")] private static partial Regex Brackets();
    [GeneratedRegex(@"(\w+)/(\w+)")] private static partial Regex Slashed();
}
