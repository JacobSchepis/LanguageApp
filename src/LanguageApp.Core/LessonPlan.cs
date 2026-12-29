namespace LanguageApp.Core;

/// <summary>Puts a lesson together: words are chosen and matched first, then sentences built, then answers typed.</summary>
public sealed class LessonPlan
{
    const int WrongOptions = 3, WrongTiles = 3, MostPairs = 5, FewestPairs = 3;

    readonly List<Card> all;
    readonly IReadOnlyCollection<string> languages;
    readonly List<Direction> directions;
    readonly Func<string, bool> canSay;
    readonly Random random;
    readonly Dictionary<Direction, int> used;
    readonly string module;

    LessonPlan(IEnumerable<Card> cards, string module, IReadOnlyCollection<string> languages, IEnumerable<Direction> directions, Func<string, bool> canSay, Random random)
    {
        all = [.. cards.Where(c => languages.Contains(c.Language))];
        this.module = module;
        this.languages = languages;
        this.directions = [.. directions.Intersect(Direction.Among(languages))];
        this.canSay = canSay;
        this.random = random;
        used = this.directions.ToDictionary(d => d, _ => 0);
    }

    /// <param name="directions">The directions to practise. Each is used about equally.</param>
    /// <param name="canSay">Whether there is a voice for a language.</param>
    public static Lesson Build(IEnumerable<Card> cards, string module, IReadOnlyCollection<string> languages, IEnumerable<Direction> directions,
        Func<string, bool> canSay, DateTime nowUtc, DateOnly today, Random random) =>
        new LessonPlan(cards, module, languages, directions, canSay, random).Build(nowUtc, today);

    Lesson Build(DateTime nowUtc, DateOnly today)
    {
        var here = LearningPath.Build(all, languages).Modules.FirstOrDefault(m => m.Name == module);
        if (here is null || directions.Count == 0) return new([], []);

        var tested = directions.Select(d => d.Tests).Distinct().ToList();
        var mixed = tested.Count > 1;
        var words = Pick(here.Words, tested, mixed ? 4 : 5, nowUtc, today);
        var sentences = Pick(here.Sentences, tested, mixed ? 3 : 4, nowUtc, today);
        List<Exercise?> choose = [], build = [], type = [];

        foreach (var w in words)
            foreach (var l in tested) choose.Add(Choose(w, l));

        // Sentences take turns between the languages. One that is known already is typed instead of built every other time.
        foreach (var (i, s) in sentences.Index())
        {
            var l = Turn(s, tested, i);
            if (i % 2 == 1 && s.Cards.Any(c => c.Language == l && c.Progress.State != CardState.New)) type.Add(Type(s, l));
            else build.Add(Build(s, l));
        }
        foreach (var l in tested.Where(canSay))
            build.Add((sentences.Count > 0 ? Listen(sentences[random.Next(sentences.Count)], l) : null) ?? (words.Count > 0 ? Listen(words[random.Next(words.Count)], l) : null));
        foreach (var (i, w) in Shuffled(words).Take(3).Index()) type.Add(Type(w, Turn(w, tested, i)));

        List<Exercise?> plan = [.. choose.Take(2), Match(words, here.Words), .. choose.Skip(2), .. Shuffled(build), .. type];
        var newWords = words.SelectMany(w => w.Cards).Where(c => tested.Contains(c.Language) && c.Progress.State == CardState.New).ToList();
        return new(newWords, [.. plan.OfType<Exercise>()]);
    }

    /// <summary>New ones first in path order, then those due, then any others.</summary>
    List<Entry> Pick(IEnumerable<Entry> entries, List<string> tested, int count, DateTime nowUtc, DateOnly today)
    {
        int Rank(Entry e)
        {
            var progress = e.Cards.Where(c => tested.Contains(c.Language)).Select(c => c.Progress).ToList();
            return progress.Any(p => p.State == CardState.New) ? 0 : progress.Any(p => Scheduler.IsDue(p, nowUtc, today)) ? 1 : 2;
        }
        return [.. entries.Where(e => e.Cards.Any(c => tested.Contains(c.Language)))
            .Select((e, i) => (e, rank: Rank(e), i)).OrderBy(x => x.rank).ThenBy(x => x.rank == 2 ? random.Next() : x.i).Take(count).Select(x => x.e)];
    }

    /// <summary>The language to test an entry in: one still new if there is one, otherwise each in turn.</summary>
    static string Turn(Entry e, List<string> tested, int i)
    {
        var fresh = tested.Where(l => e.Cards.Any(c => c.Language == l && c.Progress.State == CardState.New)).ToList();
        return fresh.Count > 0 ? fresh[i % fresh.Count] : tested[i % tested.Count];
    }

    sealed record Question(Direction Direction, Card Tests, Phrase Prompt, Phrase Answer, Marking Marking);

    /// <summary>A question about an entry that tests one language, in the direction used least so far.</summary>
    Question? Ask(Entry e, string language, Func<Question, bool>? suits = null)
    {
        foreach (var d in Shuffled(directions.Where(d => d.Tests == language)).OrderBy(d => used[d]))
        {
            var cards = Shuffled(e.Cards.Where(c => c.Language == language)).OrderBy(c => c.Progress.State != CardState.New);
            foreach (var card in cards)
                if (Ask(e, card, d) is { } q && (suits is null || suits(q)))
                {
                    used[d]++;
                    return q;
                }
        }
        return null;
    }

    Question? Ask(Entry e, Card card, Direction d)
    {
        var own = new Phrase(card.Word, card.Pronunciation, card.Language);
        var english = new Phrase(card.English, "", Direction.English);
        if (d.To == Direction.English) return new(d, card, own, english, new(Direction.English, [.. Marking.EnglishOf(card)]));

        IEnumerable<Card> right;
        Phrase prompt;
        if (d.From == Direction.English)
        {
            prompt = english;
            right = all.Where(c => c.Language == d.To && (c.English == card.English || Together(c, card) && SharesEnglish(c, card)));
        }
        else
        {
            if (card.Apart) return null;
            var source = Shuffled(e.Cards.Where(c => c.Language == d.From)).FirstOrDefault(c => Translations(c, e, d.To).Contains(card));
            if (source is null) return null;
            prompt = new(source.Word, source.Pronunciation, source.Language);
            right = Translations(source, e, d.To);
        }
        // Bangla সে, and English "He/She", do not say which of 他 and 她 is meant.
        var anyGender = d.To == "zh" && (d.From == "bn" || card.English.Contains("He/She"));
        return new(d, card, prompt, own, new(d.To, [.. right.SelectMany(Marking.WaysToWrite)], anyGender));
    }

    /// <summary>What a card can be translated to: তুমি only 你, but ভাই both 哥哥 and 弟弟.</summary>
    static List<Card> Translations(Card source, Entry e, string to)
    {
        var there = e.Cards.Where(c => c.Language == to).ToList();
        var exact = there.Where(c => SharesEnglish(c, source)).ToList();
        return exact.Count > 0 ? exact : there;
    }

    static bool Together(Card a, Card b) => a.Meaning != "" && a.Meaning == b.Meaning;
    static bool SharesEnglish(Card a, Card b) => a.English.ToLowerInvariant().Split(", ").Intersect(b.English.ToLowerInvariant().Split(", ")).Any();

    Exercise? Choose(Entry e, string language)
    {
        if (Ask(e, language) is not { } q) return null;
        var to = q.Direction.To;
        var wrong = Shuffled(all.Where(c => c.Kind == e.Kind && (to == Direction.English || c.Language == to) && e.Cards.All(own => own.Id != c.Id && !Together(own, c) && !SharesEnglish(own, c))))
            .OrderBy(c => c.Topic != module)
            .Select(c => to == Direction.English ? new Phrase(c.English, "", to) : new Phrase(c.Word, c.Pronunciation, to))
            .Where(p => q.Marking.Check(p.Text) == Mark.Wrong)
            .DistinctBy(p => p.Text).Take(WrongOptions);
        return Make(ExerciseKind.Choose, q) with { Options = Shuffled(wrong.Append(q.Answer)) };
    }

    Exercise? Match(List<Entry> words, IEnumerable<Entry> others)
    {
        var from = words.Concat(Shuffled(others.Except(words))).ToList();
        foreach (var d in Shuffled(directions).OrderBy(d => used[d]))
        {
            List<MatchPair> pairs = [];
            foreach (var e in from)
            {
                if (pairs.Count == MostPairs) break;
                var card = Shuffled(e.Cards.Where(c => c.Language == d.Tests)).FirstOrDefault();
                if (card is null || Ask(e, card, d) is not { } q) continue;
                if (pairs.All(p => p.Left.Text != q.Prompt.Text && p.Right.Text != q.Answer.Text)) pairs.Add(new(card, q.Prompt, q.Answer));
            }
            if (pairs.Count < FewestPairs) continue;
            used[d]++;
            return new(ExerciseKind.Match, d, pairs[0].Tests, pairs[0].Left, pairs[0].Right, new(d.To, [])) { Pairs = pairs };
        }
        return null;
    }

    Exercise? Build(Entry e, string language) =>
        Ask(e, language, q => Cut(q.Answer).Count > 1) is { } q ? Make(ExerciseKind.Build, q) with { Tiles = Mixed(q.Answer) } : Choose(e, language);

    Exercise? Type(Entry e, string language) => Ask(e, language) is { } q ? Make(ExerciseKind.Type, q) : null;

    /// <summary>Hear it, then put together what was said.</summary>
    Exercise? Listen(Entry e, string language)
    {
        if (e.Cards.FirstOrDefault(c => c.Language == language) is not { } card) return null;
        var said = new Phrase(card.Word, card.Pronunciation, language);
        return new(ExerciseKind.Listen, new(language, language), card, said, said, new(language, [card.Word], AnyGender: true)) { Tiles = Mixed(said) };
    }

    static Exercise Make(ExerciseKind kind, Question q) => new(kind, q.Direction, q.Tests, q.Prompt, q.Answer, q.Marking);

    static List<Tile> Cut(Phrase p) => Tiles.Cut(p.Text, p.Sound, p.Language);

    List<Tile> Mixed(Phrase answer)
    {
        var needed = Cut(answer);
        var wrong = Shuffled(all.Where(c => answer.Language == Direction.English || c.Language == answer.Language)).OrderBy(c => c.Topic != module)
            .SelectMany(c => answer.Language == Direction.English ? Tiles.Cut(c.English, "", answer.Language) : Tiles.Cut(c.Word, c.Pronunciation, c.Language))
            .Where(t => needed.All(n => !n.Text.Equals(t.Text, StringComparison.OrdinalIgnoreCase)))
            .DistinctBy(t => t.Text.ToLowerInvariant()).Take(12).ToList();
        return Shuffled(needed.Concat(Shuffled(wrong).Take(WrongTiles)));
    }

    List<T> Shuffled<T>(IEnumerable<T> items)
    {
        var list = items.ToArray();
        random.Shuffle(list);
        return [.. list];
    }
}
