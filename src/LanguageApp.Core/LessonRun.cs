namespace LanguageApp.Core;

/// <param name="MissedBefore">Whether the lesson had already seen this card missed.</param>
public sealed record Outcome(Card Card, bool Right, bool MissedBefore);

/// <summary>An answer that was marked wrong, and that the learner says is right.</summary>
/// <param name="MissedBefore">Whether the card had been missed before this answer, which still stands.</param>
public sealed record Disputed(Exercise Exercise, string Given, bool MissedBefore);

/// <summary>
/// Takes the learner through a lesson, one answer at a time. Every page with exercises uses this,
/// and decides for itself what a result means for the schedule.
/// </summary>
public sealed class LessonRun(Lesson lesson)
{
    bool missedBefore;

    public Lesson Lesson => lesson;
    public Exercise? Current => lesson.Current;
    /// <summary>Goes up with every exercise shown, also when a missed one comes straight back.</summary>
    public int Turn { get; private set; }
    /// <summary>How the current exercise was answered, or null while it is open.</summary>
    public Mark? Result { get; private set; }
    public string Given { get; private set; } = "";

    /// <summary>Only what the learner typed or built can be another right answer.</summary>
    public bool CanDispute => Result == Mark.Wrong && Given != ""
        && Current is { Kind: ExerciseKind.Type or ExerciseKind.Build } or { Kind: ExerciseKind.Read, Options.Count: 0 };

    /// <summary>Settles the current exercise. Null for Match, which is counted pair by pair.</summary>
    public Outcome? Answer(string given, Mark mark)
    {
        if (Result is not null || Current is not { } e) return null;
        (Given, Result) = (given, mark);
        return e.Kind == ExerciseKind.Match ? null : Count(e.Tests, mark != Mark.Wrong);
    }

    /// <summary>Counts one result: a whole exercise, or a pair of a Match.</summary>
    public Outcome Count(Card card, bool right)
    {
        missedBefore = lesson.HasMissed(card);
        if (!right) lesson.Miss(card);
        return new(card, right, missedBefore);
    }

    /// <summary>Goes on to the next exercise, once this one is answered.</summary>
    public void Next()
    {
        if (Result is not { } mark) return;
        lesson.Next(mark != Mark.Wrong);
        Open();
    }

    /// <summary>Counts a wrong answer as right after all and goes on. An earlier miss of the same card stays. Null if there is nothing to dispute.</summary>
    public Disputed? Dispute()
    {
        if (!CanDispute) return null;
        var disputed = new Disputed(Current!, Given, missedBefore);
        if (!missedBefore) lesson.Forgive(disputed.Exercise.Tests);
        Result = Mark.Right;
        Next();
        return disputed;
    }

    /// <summary>Leaves out exercises that are still to come, the current one included.</summary>
    public void Drop(Func<Exercise, bool> unwanted)
    {
        lesson.Drop(unwanted);
        Open();
    }

    void Open()
    {
        (Result, Given) = (null, "");
        Turn++;
    }
}
