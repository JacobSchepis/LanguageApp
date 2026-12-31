namespace LanguageApp.Core;

/// <summary>One thing to learn, with its cards in the chosen languages. There can be several in one language, such as 哥哥 and 弟弟 for "brother".</summary>
public sealed record Entry(IReadOnlyList<Card> Cards)
{
    /// <summary>Tells entries apart, whichever languages are chosen.</summary>
    public string Key => Cards[0].Meaning is { Length: > 0 } meaning ? meaning : Cards[0].Id.ToString();
    public CardKind Kind => Cards[0].Kind;
    /// <summary>What is worth knowing about it in these languages.</summary>
    public string Note => Notes(Cards);
    public static string Notes(IEnumerable<Card> cards) => string.Join(' ', cards.Select(c => c.Note).Where(n => n != "").Distinct());
    public string Section => Cards[0].Section;

    /// <summary>
    /// One English heading for all the cards: "to eat, to drink" covers 吃 and 喝, and "brother" covers "older brother".
    /// Without such a one, each different English is given.
    /// </summary>
    public string Title
    {
        get
        {
            var all = Cards.Select(c => c.English).Distinct().ToList();
            if (all.Count == 1) return all[0];
            bool Covers(string whole, string part) => whole == part || Ways(whole).Contains(Marking.WithoutBrackets(part), StringComparer.OrdinalIgnoreCase);
            return all.FirstOrDefault(a => !a.Contains('(') && all.All(b => Covers(a, b)))
                ?? all.FirstOrDefault(a => all.All(b => $" {b} ".Contains($" {a} ", StringComparison.OrdinalIgnoreCase)))
                ?? string.Join(" / ", all);
        }
    }

    IEnumerable<string> Ways(string english) => Marking.EnglishOf(new Card { English = english, Kind = Kind });
}

/// <param name="IsOwn">Made by the learner, so it stands beside the path and not on it.</param>
public sealed record Module(string Name, IReadOnlyList<Entry> Words, IReadOnlyList<Entry> Sentences, bool IsOwn)
{
    public IEnumerable<Card> Cards => Words.Concat(Sentences).SelectMany(e => e.Cards);
    public int Count => Cards.Count();
    /// <summary>Cards answered at least once in a lesson, or marked as already known.</summary>
    public int Started => Cards.Count(c => c.Progress.State != CardState.New);
    public bool IsFinished => Started == Count;
}

/// <summary>
/// The modules in their suggested order. The languages share them, but only the chosen languages count towards progress.
/// Every module is open; the order only suggests.
/// </summary>
/// <param name="Next">The module to point out, or null when every module on the path is finished.</param>
public sealed record LearningPath(IReadOnlyList<Module> Modules, Module? Next)
{
    /// <summary>Entries by group, in order. Those without a group come last.</summary>
    public static IEnumerable<(string Name, IReadOnlyList<Entry> Entries)> Sections(IEnumerable<Entry> entries) =>
        entries.GroupBy(e => e.Section).OrderBy(g => g.Key == "").Select(g => (g.Key, (IReadOnlyList<Entry>)[.. g]));

    public static LearningPath Build(IEnumerable<Card> cards, IReadOnlyCollection<string> languages)
    {
        var modules = cards.Where(c => languages.Contains(c.Language) && c.Topic != "")
            .GroupBy(c => c.Topic)
            .Select(g =>
            {
                var inOrder = g.OrderByDescending(c => c.IsStarter).ThenBy(c => c.IsStarter ? default : c.AddedUtc).ThenBy(c => c.Position).ToList();
                var entries = inOrder.GroupBy(c => c.Meaning == "" ? c.Id.ToString() : c.Meaning).Select(m => new Entry([.. m])).ToList();
                Entry[] Of(CardKind kind) => [.. entries.Where(e => e.Kind == kind)];
                return (module: new Module(g.Key, Of(CardKind.Word), Of(CardKind.Sentence), !inOrder[0].IsStarter), first: inOrder[0]);
            })
            .OrderBy(m => m.module.IsOwn).ThenBy(m => m.first.IsStarter ? default : m.first.AddedUtc).ThenBy(m => m.first.Position)
            .Select(m => m.module).ToList();

        // Carry on from the furthest module begun, so skipping ahead moves the suggestion along too.
        var path = modules.Where(m => !m.IsOwn).ToList();
        var furthest = Math.Max(0, path.FindLastIndex(m => m.Started > 0));
        var next = path.Skip(furthest).Concat(path.Take(furthest)).FirstOrDefault(m => !m.IsFinished);
        return new(modules, next);
    }
}
