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

    static int Round(double days) => (int)Math.Round(days, MidpointRounding.AwayFromZero);
}
