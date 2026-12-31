namespace LanguageApp.Core;

/// <summary>What a lesson is about: a module or part of one, or without a module, everything the learner has started.</summary>
/// <param name="Group">Only the words of this group. Empty for those without a group, null for all.</param>
public sealed record LessonScope(string Module = "", string? Group = null, bool SentencesOnly = false)
{
    public static readonly LessonScope Practice = new();
}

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

    LessonPlan(IEnumerable<Card> cards, IReadOnlyCollection<string> languages, IEnumerable<Direction> directions, Func<string, bool> canSay, Random random)
    {
        all = [.. cards.Where(c => languages.Contains(c.Language))];
        this.languages = languages;
        this.directions = [.. directions.Intersect(Direction.Among(languages))];
        this.canSay = canSay;
        this.random = random;
        used = this.directions.ToDictionary(d => d, _ => 0);
    }

    /// <param name="directions">The directions to practise. Each is used about equally.</param>
    /// <param name="canSay">Whether there is a voice for a language.</param>
    public static Lesson Build(IEnumerable<Card> cards, LessonScope scope, IReadOnlyCollection<string> languages, IEnumerable<Direction> directions,
        Func<string, bool> canSay, DateTime nowUtc, DateOnly today, Random random) =>
        new LessonPlan(cards, languages, directions, canSay, random).Build(scope, nowUtc, today);

    /// <summary>Exercises on sentences made for the learner: each is built or heard once, and then a few are typed.</summary>
    /// <param name="made">The sentences, as cards.</param>
    /// <param name="cards">The learner's own cards, for wrong answers.</param>
    public static Lesson FromSentences(IReadOnlyCollection<Card> made, IEnumerable<Card> cards, IReadOnlyCollection<string> languages, IEnumerable<Direction> directions,
        Func<string, bool> canSay, Random random) =>
        new LessonPlan(made.Concat(cards), languages, directions, canSay, random).FromSentences(made);

    Lesson FromSentences(IReadOnlyCollection<Card> made)
    {
        const int HearEvery = 4, Typed = 3;
        var tested = directions.Select(d => d.Tests).Distinct().ToList();
        if (tested.Count == 0) return new([], []);
        var sentences = Shuffled(made.Where(c => languages.Contains(c.Language)).GroupBy(c => c.Meaning).Select(g => new Entry([.. g])));
        List<Exercise?> plan = [];
        foreach (var (i, s) in sentences.Index())
        {
            var l = Turn(s, tested, i);
            plan.Add(i % HearEvery == HearEvery - 1 && canSay(l) ? Listen(s, l) : Build(s, l));
        }
        // The other language's turn, so that a sentence is not simply repeated.
        foreach (var (i, s) in sentences.Take(Typed).Index()) plan.Add(Type(s, Turn(s, tested, i + 1)));
        return new([], [.. plan.OfType<Exercise>()]);
    }

    /// <summary>One exercise of the given kind from anywhere on the path, to show what it is like. Null if there is nothing to make it from.</summary>
    /// <param name="choices">For Read: whether to choose from four or to type.</param>
    public static Exercise? Example(ExerciseKind kind, IReadOnlyCollection<Card> cards, IReadOnlyCollection<string> languages, Random random, bool choices = false)
    {
        var modules = LearningPath.Build(cards, languages).Modules.ToArray();
        random.Shuffle(modules);
        foreach (var module in modules)
        {
            var plan = new LessonPlan(cards, languages, Direction.Among(languages), _ => true, random);
            var words = plan.Shuffled(module.Words);
            if (kind == ExerciseKind.Match)
            {
                if (plan.Match(words, []) is { } match) return match;
                continue;
            }
            foreach (var e in kind is ExerciseKind.Build or ExerciseKind.Listen ? plan.Shuffled(module.Sentences) : words)
            {
                var language = languages.ElementAt(random.Next(languages.Count));
                var made = kind switch
                {
                    ExerciseKind.Choose => plan.Choose(e, language),
                    ExerciseKind.Build => plan.Build(e, language),
                    ExerciseKind.Type => plan.Type(e, language),
                    ExerciseKind.Listen => plan.Listen(e, language),
                    _ => plan.Read(e, language, choices)
                };
                if (made?.Kind == kind) return made;     // a sentence of one word is chosen, not built
            }
        }
        return null;
    }

    /// <summary>The words and sentences a lesson can draw on.</summary>
    (List<Entry> Words, List<Entry> Sentences) Within(LessonScope scope)
    {
        // Practice brings back what was started, and introduces nothing.
        var modules = LearningPath.Build(scope == LessonScope.Practice ? all.Where(c => c.Progress.State != CardState.New) : all, languages).Modules
            .Where(m => scope == LessonScope.Practice || m.Name == scope.Module).ToList();
        return ([.. modules.SelectMany(m => m.Words).Where(e => !scope.SentencesOnly && (scope.Group is null || e.Section == scope.Group))],
            [.. modules.SelectMany(m => m.Sentences).Where(_ => scope.Group is null)]);
    }

    Lesson Build(LessonScope scope, DateTime nowUtc, DateOnly today)
    {
        if (directions.Count == 0) return new([], []);
        var here = Within(scope);

        var tested = directions.Select(d => d.Tests).Distinct().ToList();
        var mixed = tested.Count > 1;
        var words = Pick(here.Words, tested, tested.Count switch { 1 => 5, 2 => 4, _ => 3 }, nowUtc, today);
        var sentences = Pick(here.Sentences, tested, words.Count == 0 ? 8 : mixed ? 3 : 4, nowUtc, today);
        List<Exercise?> choose = [], build = [], type = [];

        foreach (var w in words)
            foreach (var l in tested) choose.Add(Choose(w, l));

        // Reading: chosen from four while the word is new, typed afterwards.
        foreach (var l in tested)
            foreach (var read in Shuffled(words).Select(w => Read(w, l)).OfType<Exercise>().Take(mixed ? 1 : 2))
                (read.Options.Count > 0 ? choose : type).Add(read);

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
        tested = [.. tested.Where(l => e.Cards.Any(c => c.Language == l))];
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
        // Bangla সে, Hindi वह and English "He/She" do not say which of 他 and 她 is meant.
        var anyGender = d.To == "zh" && (d.From != Direction.English || card.English.Contains("He/She"));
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
            .OrderBy(c => c.Topic != q.Tests.Topic)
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
        Ask(e, language, q => Cut(q.Answer).Count > 1) is { } q ? Make(ExerciseKind.Build, q) with { Tiles = Mixed(q.Answer, q.Tests.Topic) } : Choose(e, language);

    Exercise? Type(Entry e, string language) => Ask(e, language) is { } q ? Make(ExerciseKind.Type, q) : null;

    /// <summary>Hear it, then put together what was said.</summary>
    Exercise? Listen(Entry e, string language)
    {
        if (e.Cards.FirstOrDefault(c => c.Language == language) is not { } card) return null;
        var said = new Phrase(card.Word, card.Pronunciation, language);
        return new(ExerciseKind.Listen, new(language, language), card, said, said, new(language, [card.Word], AnyGender: true)) { Tiles = Mixed(said, card.Topic) };
    }

    /// <summary>See the word in its script and say how it is read.</summary>
    /// <param name="choices">Whether to choose from four. If not said, only while the word is new.</param>
    Exercise? Read(Entry e, string language, bool? choices = null)
    {
        if (Shuffled(e.Cards.Where(c => c.Language == language && c.Pronunciation != "")).FirstOrDefault() is not { } card) return null;
        Phrase Sound(Card c) => new(c.Pronunciation, "", language);
        var marking = new Marking(language, Answers.Spellings(card.Pronunciation), Reading: true);
        var exercise = new Exercise(ExerciseKind.Read, new(language, language), card, new(card.Word, "", language), Sound(card), marking);
        if (!(choices ?? card.Progress.State == CardState.New)) return exercise;

        // Words of about the same length, so that the number of syllables does not give it away.
        var wrong = Shuffled(all.Where(c => c.Language == language && c.Kind == card.Kind && c.Pronunciation != "" && c.Word != card.Word && marking.Check(c.Pronunciation) == Mark.Wrong))
            .OrderBy(c => Math.Abs(c.Word.Length - card.Word.Length)).Select(Sound).DistinctBy(p => p.Text).Take(WrongOptions).ToList();
        return wrong.Count == 0 ? exercise : exercise with { Options = Shuffled(wrong.Append(exercise.Answer)) };
    }

    static Exercise Make(ExerciseKind kind, Question q) => new(kind, q.Direction, q.Tests, q.Prompt, q.Answer, q.Marking);

    static List<Tile> Cut(Phrase p) => Tiles.Cut(p.Text, p.Sound, p.Language);

    /// <param name="topic">The module to take the wrong tiles from, if it has enough.</param>
    List<Tile> Mixed(Phrase answer, string topic)
    {
        var needed = Cut(answer);
        var wrong = Shuffled(all.Where(c => answer.Language == Direction.English || c.Language == answer.Language)).OrderBy(c => c.Topic != topic)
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
