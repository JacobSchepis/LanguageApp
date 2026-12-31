using System.Text;
using System.Text.Json;

namespace LanguageApp.Core;

/// <summary>A letter of an alphabet, or a Mandarin radical.</summary>
/// <param name="Text">Written as "letter" in the JSON.</param>
/// <param name="Meaning">For radicals.</param>
/// <param name="Forms">Other shapes of a radical: how it looks inside a character, or its traditional form.</param>
/// <param name="Examples">Characters the radical can be seen in.</param>
/// <param name="Strokes">How many strokes the traditional form of a radical has.</param>
public sealed record Letter([property: System.Text.Json.Serialization.JsonPropertyName("letter")] string Text, string Sound, string Group = "",
    string Meaning = "", string[]? Forms = null, string[]? Examples = null, int Strokes = 0)
{
    public bool IsRadical => Meaning != "";
}

/// <param name="Part">The heading several groups stand under. Empty for none.</param>
public sealed record LetterGroup(string Name, IReadOnlyList<Letter> Letters, string Part = "");

/// <summary>The scripts, and exercises on them. Results are not saved.</summary>
public static class Letters
{
    public const string Common = "Start with these";
    const int MostAsked = 8, Options = 4, FewestPairs = 3, MostPairs = 5;

    static readonly Dictionary<string, IReadOnlyList<LetterGroup>> loaded = [];

    public static IReadOnlyList<LetterGroup> In(string language) => loaded.TryGetValue(language, out var groups) ? groups : loaded[language] = Load(language);

    /// <summary>Every letter once.</summary>
    public static IReadOnlyList<Letter> All(string language) => [.. In(language).Where(g => g.Part != Common).SelectMany(g => g.Letters)];

    static IReadOnlyList<LetterGroup> Load(string language)
    {
        var name = language switch { "bn" => "bangla-letters.json", "hi" => "hindi-letters.json", _ => "radicals.json" };
        using var file = typeof(Letters).Assembly.GetManifestResourceStream(name)!;
        var letters = JsonSerializer.Deserialize<Letter[]>(file, JsonSerializerOptions.Web)!;
        var named = letters.Where(l => l.Group != "").GroupBy(l => l.Group);
        if (language != "zh") return [.. named.Select(g => new LetterGroup(g.Key, [.. g]))];

        // The rare long ones share a group.
        static string Strokes(int n) => n switch { 1 => "1 stroke", <= 10 => $"{n} strokes", <= 12 => "11 and 12 strokes", _ => "13 to 17 strokes" };
        return [.. named.Select(g => new LetterGroup(g.Key, [.. g], Common)), .. letters.GroupBy(l => Strokes(l.Strokes)).Select(g => new LetterGroup(g.Key, [.. g], $"All {letters.Length} radicals"))];
    }

    /// <summary>A word to see a letter in, preferably at the start and short. Null for radicals, which have their own examples.</summary>
    public static Card? Example(Letter letter, string language, IEnumerable<Card> cards)
    {
        if (letter.IsRadical) return null;
        var words = cards.Where(c => c.Language == language && c.Kind == CardKind.Word && c.IsStarter);
        var text = letter.Text.Normalize();
        if (char.IsDigit(text[0]))
        {
            string[] numbers = ["zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine"];
            return words.FirstOrDefault(c => c.English == numbers[(int)char.GetNumericValue(text[0])]);
        }
        if (letter.Group.StartsWith("Vowel signs") || letter.Group.StartsWith("Other signs"))
        {
            if (text.Length == 1) return null;     // ক itself, to compare with
            text = text[1..];     // the sign, on whatever letter
        }
        const string Joiners = "\u094d\u09cd", Dots = "\u093c\u09bc";
        // Not as part of another letter: ড is not to be seen in ড়, nor ক in ক্ষ.
        int Place(string word)
        {
            for (var i = word.IndexOf(text, StringComparison.Ordinal); i >= 0; i = word.IndexOf(text, i + 1, StringComparison.Ordinal))
            {
                var end = i + text.Length;
                if (Joiners.Contains(text[^1]) || (end == word.Length || !(Joiners + Dots).Contains(word[end])) && (i == 0 || !Joiners.Contains(word[i - 1]))) return i;
            }
            return -1;
        }
        return words.Select(c => (Card: c, At: Place(c.Word.Normalize()))).Where(x => x.At >= 0)
            .OrderBy(x => x.At > 0).ThenBy(x => x.Card.Word.Length).ThenBy(x => x.Card.Position).Select(x => x.Card).FirstOrDefault();
    }

    /// <summary>For each letter a word that has it, or for a radical a word with a character built from it. No word twice.</summary>
    public static List<Card> Words(LetterGroup group, string language, IReadOnlyCollection<Card> cards)
    {
        var words = cards.Where(c => c.Language == language && c.Kind == CardKind.Word).OrderBy(c => c.Word.Length).ThenBy(c => c.Position).ToList();
        List<Card> found = [];
        foreach (var l in group.Letters)
        {
            var parts = (l.Forms ?? []).Concat(l.Examples ?? []).Append(l.Text).ToList();
            var word = l.IsRadical ? words.FirstOrDefault(c => !found.Contains(c) && parts.Any(c.Word.Contains)) : Example(l, language, cards);
            if (word is not null && !found.Contains(word)) found.Add(word);
        }
        return found;
    }

    /// <summary>Exercises on some letters: see one and choose its sound or meaning, match pairs, then the other way round.</summary>
    /// <param name="cards">Words to take examples from.</param>
    public static List<Exercise> Practise(IReadOnlyList<Letter> letters, string language, IReadOnlyCollection<Card> cards, Random random)
    {
        T[] Shuffled<T>(IEnumerable<T> items) { var list = items.ToArray(); random.Shuffle(list); return list; }

        var all = All(language);
        // 阝 is two radicals, so on its own it cannot be asked.
        var shared = all.SelectMany(l => l.Forms ?? []).Concat(all.Select(l => l.Text)).GroupBy(f => f).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet();
        var asked = Shuffled(letters).Take(MostAsked).ToList();

        Card Make(Letter l, string? shown = null) => new()
        {
            Id = Guid.NewGuid(), Language = language, Word = l.Text, Pronunciation = l.Sound, English = l.Meaning,
            Note = l.IsRadical ? Seen(l, shown ?? l.Text) : Example(l, language, cards) is { } c ? $"As in {c.Word}, {c.English}." : ""
        };
        static string Seen(Letter l, string shown) => string.Join(' ', new[]
        {
            shown != l.Text ? $"A form of {l.Text}." : l.Forms is { } f ? $"Also written {string.Join(" or ", f)}." : "",
            l.Examples is { } e ? $"You can see it in {string.Join(" and ", e)}." : ""
        }.Where(s => s != ""));

        static string Answer(Letter l) => l.IsRadical ? l.Meaning : l.Sound;
        Phrase Shape(Letter l, string? form = null) => new(form ?? l.Text, "", language);
        Phrase Say(Letter l) => new(Answer(l), "", Direction.English);
        // One that shares a sound (স is "s, sh") or a shape (月 is moon, and meat) would be right too.
        static bool Alike(Letter a, Letter b) => Answer(a).Split(", ").Intersect(Answer(b).Split(", ")).Any()
            || (a.Forms ?? []).Append(a.Text).Intersect((b.Forms ?? []).Append(b.Text)).Any();
        // Those of the same group come first, since they are learned together.
        Letter[] Others(Letter l) => [.. Shuffled(all.Where(o => !Alike(o, l))).OrderBy(o => !letters.Contains(o)).ThenBy(o => o.Group != l.Group).DistinctBy(Answer).Take(Options - 1)];

        Exercise Read(Letter l)
        {
            var form = Shuffled((l.Forms ?? []).Append(l.Text).Where(f => !shared.Contains(f) || f == l.Text))[0];
            return new(ExerciseKind.Choose, new(language, Direction.English), Make(l, form), Shape(l, form), Say(l), new(Direction.English, [Answer(l)], Exact: true))
            { Ask = l.IsRadical ? "What does this radical mean?" : "How does this sound?", Options = Shuffled(Others(l).Select(Say).Append(Say(l))) };
        }
        Exercise Find(Letter l) =>
            new(ExerciseKind.Choose, new(Direction.English, language), Make(l), Say(l), Shape(l), new(language, [l.Text], Exact: true))
            { Ask = l.IsRadical ? "Which radical means this?" : "Which one sounds like this?", Options = Shuffled(Others(l).Select(o => Shape(o)).Append(Shape(l))) };

        List<Exercise> plan = [.. asked.Select(Read)];
        List<Letter> paired = [];
        foreach (var l in Shuffled(letters))
            if (paired.Count < MostPairs && !paired.Any(p => Alike(p, l))) paired.Add(l);
        var pairs = paired.Select(l => new MatchPair(Make(l), Shape(l), Say(l))).ToList();
        if (pairs.Count >= FewestPairs)
            plan.Add(new(ExerciseKind.Match, new(language, Direction.English), pairs[0].Tests, pairs[0].Left, pairs[0].Right, new(Direction.English, [])) { Pairs = pairs });
        plan.AddRange(Shuffled(asked).Select(Find));
        return plan;
    }
}
