namespace LanguageApp.Core;

/// <summary>What the browser asks for. The words are sent as card ids, so the server decides what reaches the AI.</summary>
/// <param name="Avoid">The English of sentences already seen, so that new ones come back.</param>
public sealed record SentenceRequest(string[] Languages, Guid[] Cards, string[] Avoid);

/// <param name="IsSample">No AI is set up, so these are sentences from the modules.</param>
public sealed record SentenceReply(MadeSentence[] Sentences, bool IsSample);

/// <summary>One word of a sentence and what it means there.</summary>
public sealed record MadeWord(string Text, string Sound, string Meaning);

/// <param name="Also">Other right ways to say it.</param>
public sealed record MadeVersion(string Language, string Text, string Sound, string[] Also, MadeWord[] Words);

/// <summary>A sentence made from the learner's words, said in each of their languages.</summary>
public sealed record MadeSentence(string English, string[] AlsoEnglish, MadeVersion[] In, string Note = "")
{
    public const int PerRequest = 8, MostWords = 20, MostAvoided = 60;
    /// <summary>The module that kept sentences go into.</summary>
    public const string Module = "My sentences";
    const int MostAlso = 6;

    /// <summary>As cards, so that they can be practised and kept like any others.</summary>
    public List<Card> ToCards()
    {
        var meaning = Guid.NewGuid().ToString("N");
        return [.. In.Select((v, i) => new Card
        {
            Id = Guid.NewGuid(), Language = v.Language, Meaning = meaning, Kind = CardKind.Sentence, Topic = Module, Position = i,
            Word = v.Text, Pronunciation = v.Sound, English = English, Note = Note,
            Accepted = string.Join('\n', v.Also), AcceptedEnglish = string.Join('\n', AlsoEnglish)
        })];
    }

    /// <summary>Tidies what a writer returned, and leaves out any sentence that could not be practised. AI output is never taken on trust.</summary>
    public static MadeSentence[] Usable(IEnumerable<MadeSentence?> made, IReadOnlyCollection<string> languages, IReadOnlyCollection<string> avoid)
    {
        var seen = avoid.Select(Answers.Flatten).ToHashSet();
        return [.. made.OfType<MadeSentence>().Select(s => Tidy(s, languages)).OfType<MadeSentence>().Where(s => seen.Add(Answers.Flatten(s.English))).Take(PerRequest)];
    }

    static MadeSentence? Tidy(MadeSentence s, IReadOnlyCollection<string> languages)
    {
        var versions = languages.Select(l => (s.In ?? []).FirstOrDefault(v => v?.Language == l) is { } v ? Tidy(v) : null).OfType<MadeVersion>().ToArray();
        var english = Line(s.English);
        if (versions.Length != languages.Count || english == "" || !english.Any(char.IsAsciiLetter)) return null;
        var note = (s.Note ?? "").Trim();
        return new(english, Others(s.AlsoEnglish, english), versions, note.Length > Card.MaxExample ? "" : note);
    }

    static MadeVersion? Tidy(MadeVersion v)
    {
        var (text, sound) = (Line(v.Text), Line(v.Sound));
        // Latin letters in the text would mean it is not in its own script.
        if (sound == "" || !InScript(text, v.Language) || text.Any(char.IsAsciiLetter)) return null;
        var words = (v.Words ?? []).OfType<MadeWord>().Select(w => new MadeWord(Line(w.Text), Line(w.Sound), Line(w.Meaning)))
            .Where(w => w.Text != "" && w.Meaning != "" && text.Contains(w.Text, StringComparison.Ordinal));
        return new(v.Language, text, sound, Others(v.Also, text), [.. words]);
    }

    static bool InScript(string text, string language) => text.Any(c => language switch
    {
        "bn" => c is >= '\u0980' and <= '\u09ff',
        "hi" => c is >= '\u0900' and <= '\u097f',
        _ => c is >= '\u4e00' and <= '\u9fff'
    });

    static string[] Others(string[]? also, string own) => [.. (also ?? []).Select(Line).Where(a => a != "" && a != own).Distinct().Take(MostAlso)];

    /// <summary>On one line, or empty if it is too long to be a sentence.</summary>
    static string Line(string? s)
    {
        s = string.Join(' ', (s ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return s.Length > Card.MaxText ? "" : s;
    }

    /// <summary>Whether a sentence has a word in it. Endings may be added, as in মাছ and মাছের, so only the start has to fit.</summary>
    public static bool Uses(string sentence, Card word)
    {
        if (word.Language == "zh") return sentence.Contains(word.Word, StringComparison.Ordinal);
        var parts = sentence.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var own = word.Word.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (own.Length > 1) return $" {sentence} ".Contains($" {word.Word}", StringComparison.Ordinal);
        return parts.Any(p => Bare(p) == word.Word || word.Word.Length >= 3 && p.StartsWith(word.Word, StringComparison.Ordinal));
    }

    static string Bare(string s) => s.Trim('।', '?', '!', ',', '.', ';', ':', '"');
}

/// <summary>Ready-made choices of words to make sentences from.</summary>
/// <param name="Pick">Which words it stands for. Those that involve chance differ each time.</param>
public sealed record WordPreset(string Name, string About, Func<LearningPath, Random, List<Entry>> Pick)
{
    const int Some = 12;

    public static readonly IReadOnlyList<WordPreset> All =
    [
        new("Words I've started", "Up to 12, picked at random", (path, random) => Few(Words(path).Where(e => e.Cards.Any(c => c.Progress.State != CardState.New)), random)),
        new("Words I keep missing", "The ones you miss most", (path, _) => [.. Words(path).Where(e => Misses(e) > 0).OrderByDescending(Misses).Take(Some)]),
        new("Surprise me", "Two random groups", (path, random) =>
        {
            var groups = path.Modules.SelectMany(m => LearningPath.Sections(m.Words)).Where(g => g.Name != "").Select(g => g.Entries).ToArray();
            random.Shuffle(groups);
            return [.. groups.Take(2).SelectMany(g => g)];
        }),
        Situation("Ordering food", ("Eating out", "Ordering and paying"), ("Eating out", "Dishes"), ("Food", "Everyday basics")),
        Situation("Shopping", ("At the market", "Prices"), ("At the market", "Shopping"), ("Food", "Fruit and vegetables")),
        Situation("Getting somewhere", ("Getting around", "Transport"), ("Finding your way", "Directions"), ("Finding your way", "Places")),
        Situation("Family life", ("Family", "Parents and grandparents"), ("Family", "Brothers and sisters"), ("Actions", "Everyday verbs")),
        Situation("Making plans", ("Making plans", "Planning"), ("Time", "Days"), ("Actions", "Coming and going"))
    ];

    static WordPreset Situation(string name, params (string Module, string Group)[] groups) =>
        new(name, string.Join(", ", groups.Select(g => g.Group.ToLowerInvariant())),
            (path, _) => [.. groups.SelectMany(g => path.Modules.Where(m => m.Name == g.Module).SelectMany(m => m.Words).Where(e => e.Section == g.Group))]);

    static IEnumerable<Entry> Words(LearningPath path) => path.Modules.SelectMany(m => m.Words);

    /// <summary>Two right answers take a new word through its learning steps, so more than that means some were wrong.</summary>
    static int Misses(Entry e) => e.Cards.Sum(c => c.Progress.Lapses + (c.Progress.State == CardState.Learning ? Math.Max(0, c.Progress.Repetitions - 2) : 0));

    static List<Entry> Few(IEnumerable<Entry> entries, Random random)
    {
        var list = entries.ToArray();
        random.Shuffle(list);
        return [.. list.Take(Some)];
    }
}
