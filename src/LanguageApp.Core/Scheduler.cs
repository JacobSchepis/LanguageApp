namespace LanguageApp.Core;

/// <summary>Spaced repetition: two short learning steps, then day intervals that grow with a per-card ease.</summary>
public static class Scheduler
{
    public const double StartingEase = 2.5, LowestEase = 1.3;
    public const int LongestInterval = 365;

    /// <param name="today">The learner's local day, which the server cannot know.</param>
    public static Progress Answer(Progress p, Grade grade, DateTime nowUtc, DateOnly today)
    {
        var next = p with { Repetitions = p.Repetitions + 1, FirstStudied = p.FirstStudied ?? today };

        Progress Learn(int step, int minutes) => next with { State = CardState.Learning, Step = step, DueAtUtc = nowUtc.AddMinutes(minutes), DueOn = null };
        Progress Review(int days)
        {
            days = Math.Min(days, LongestInterval);
            return next with { State = CardState.Review, Step = 0, IntervalDays = days, DueOn = today.AddDays(days), DueAtUtc = null };
        }

        if (p.State != CardState.Review)
            return grade switch
            {
                Grade.Again => Learn(0, 1),
                Grade.Hard => Learn(p.Step, 6),
                Grade.Good when p.Step == 0 => Learn(1, 10),
                Grade.Good => Review(Math.Max(1, p.IntervalDays)),
                _ => Review(Math.Max(4, p.IntervalDays))
            };

        if (grade == Grade.Again)
        {
            next = next with { Lapses = p.Lapses + 1, Ease = Math.Max(LowestEase, p.Ease - .2), IntervalDays = Math.Max(1, Round(p.IntervalDays * .3)) };
            return Learn(1, 5);
        }

        var (factor, atLeast, easeChange) = grade switch
        {
            Grade.Hard => (1.2, 1, -.15),
            Grade.Good => (p.Ease, 2, 0),
            _ => (p.Ease * 1.3, 3, .15)
        };
        next = next with { Ease = Math.Max(LowestEase, p.Ease + easeChange) };
        return Review(Math.Max(p.IntervalDays + atLeast, Round(p.IntervalDays * factor)));
    }

    /// <summary>For a word the learner knew before using the app: checked on in three weeks or more.</summary>
    /// <param name="index">The card's place among those marked together, to spread their checks over two weeks.</param>
    public static Progress AlreadyKnown(DateOnly today, int index = 0)
    {
        var days = 21 + index % 14;
        // Dated yesterday, so that it does not use up today's new cards.
        return new() { State = CardState.Review, IntervalDays = days, Repetitions = 1, FirstStudied = today.AddDays(-1), DueOn = today.AddDays(days) };
    }

    /// <summary>
    /// What a lesson exercise does to a card. A lesson may ask a card before it is due: getting it right then changes nothing,
    /// and missing it brings the card back today without counting as forgotten.
    /// </summary>
    /// <param name="missedBefore">Whether this lesson already saw the card missed. A second try then earns no longer interval.</param>
    public static Progress AfterExercise(Progress p, bool right, bool missedBefore, DateTime nowUtc, DateOnly today) =>
        p.State == CardState.Review && right && missedBefore ? p
        : p.State == CardState.Review && !IsDue(p, nowUtc, today) ? right ? p : p with { DueOn = today }
        : Answer(p, right ? Grade.Good : Grade.Again, nowUtc, today);

    /// <summary>Whether a card already started should be asked now.</summary>
    public static bool IsDue(Progress p, DateTime nowUtc, DateOnly today) => p.DueAtUtc <= nowUtc || p.DueOn <= today;

    static int Round(double days) => (int)Math.Round(days, MidpointRounding.AwayFromZero);
}
