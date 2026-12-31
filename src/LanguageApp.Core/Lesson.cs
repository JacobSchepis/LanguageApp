namespace LanguageApp.Core;

public enum ExerciseKind { Choose, Match, Build, Type, Listen, Read }

/// <summary>From one language to another. "en" is English.</summary>
public sealed record Direction(string From, string To)
{
    public const string English = "en";
    public string Key => $"{From}-{To}";
    /// <summary>The language being tested. Between two learned languages it is the one being produced.</summary>
    public string Tests => To == English ? From : To;

    /// <summary>Every direction between English and the languages being learned.</summary>
    public static List<Direction> Among(IReadOnlyCollection<string> languages) =>
        [.. languages.Append(English).SelectMany(a => languages.Append(English).Where(b => b != a).Select(b => new Direction(a, b)))];
}

public sealed record Phrase(string Text, string Sound, string Language);

public sealed record MatchPair(Card Tests, Phrase Left, Phrase Right);

/// <param name="Tests">The card the result counts for.</param>
/// <param name="Prompt">What is shown, or for Listen what is heard.</param>
/// <param name="Answer">The answer to show afterwards.</param>
/// <param name="Options">For Choose, and for Read when the word is new, with the right one among them.</param>
/// <param name="Tiles">For Build and Listen, shuffled, with a few that do not belong.</param>
/// <param name="Pairs">For Match.</param>
public sealed record Exercise(ExerciseKind Kind, Direction Direction, Card Tests, Phrase Prompt, Phrase Answer, Marking Marking)
{
    /// <summary>What to do, in place of the usual instruction.</summary>
    public string Ask { get; init; } = "";
    public IReadOnlyList<Phrase> Options { get; init; } = [];
    public IReadOnlyList<Tile> Tiles { get; init; } = [];
    public IReadOnlyList<MatchPair> Pairs { get; init; } = [];
}

/// <summary>Runs through the exercises. A missed one returns at the end until it is right.</summary>
public sealed class Lesson(IReadOnlyList<Card> newWords, IReadOnlyList<Exercise> exercises)
{
    Queue<Exercise> waiting = new(exercises);
    readonly List<Card> missed = [];

    /// <summary>Words to introduce first, because the learner has not met them.</summary>
    public IReadOnlyList<Card> NewWords => newWords;
    public int Total { get; private set; } = exercises.Count;
    public int Done => Total - waiting.Count;
    public Exercise? Current => waiting.TryPeek(out var e) ? e : null;
    public IReadOnlyList<Card> Missed => missed;
    public bool HasMissed(Card card) => missed.Any(m => m.Id == card.Id);

    public void Miss(Card card) { if (!HasMissed(card)) missed.Add(card); }

    /// <summary>Takes a miss back, when the learner's answer was right after all.</summary>
    public void Forgive(Card card) => missed.RemoveAll(m => m.Id == card.Id);

    /// <summary>Leaves out every exercise of one kind that is still to come. They count for nothing, right or wrong.</summary>
    public void Drop(ExerciseKind kind) => Drop(e => e.Kind == kind);

    public void Drop(Func<Exercise, bool> unwanted)
    {
        var before = waiting.Count;
        waiting = new(waiting.Where(e => !unwanted(e)));
        Total -= before - waiting.Count;
    }

    public void Next(bool right)
    {
        if (waiting.TryDequeue(out var e) && !right) waiting.Enqueue(e);
    }
}
