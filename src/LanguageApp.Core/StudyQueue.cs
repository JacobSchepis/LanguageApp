namespace LanguageApp.Core;

/// <param name="Next">The card to show now, or null when there is nothing left for the moment.</param>
/// <param name="ToReview">Learning cards and reviews due today.</param>
/// <param name="NewToday">New cards still allowed today.</param>
/// <param name="NewLeft">New cards in total, allowed or not.</param>
public sealed record StudyQueue(Card? Next, int ToReview, int NewToday, int NewLeft)
{
    const int LookAheadMinutes = 20;

    /// <param name="topic">Empty for every topic.</param>
    /// <param name="allowance">New cards allowed today in this language, across all topics.</param>
    public static StudyQueue Build(IEnumerable<Card> cards, string language, string topic, int allowance, DateTime nowUtc, DateOnly today)
    {
        var inLanguage = cards.Where(c => c.Language == language).ToList();
        var chosen = topic == "" ? inLanguage : inLanguage.Where(c => c.Topic == topic).ToList();

        var learning = chosen.Where(c => c.Progress.State == CardState.Learning).OrderBy(c => c.Progress.DueAtUtc).ToList();
        var reviews = chosen.Where(c => c.Progress.State == CardState.Review && c.Progress.DueOn <= today).OrderBy(c => c.Progress.DueOn).ToList();
        var fresh = InOrder(chosen.Where(c => c.Progress.State == CardState.New)).ToList();
        var left = Math.Max(0, allowance - inLanguage.Count(c => c.Progress.FirstStudied == today));

        var next = learning.FirstOrDefault(c => c.Progress.DueAtUtc <= nowUtc)
            ?? reviews.FirstOrDefault()
            ?? (left > 0 ? fresh.FirstOrDefault() : null)
            ?? learning.FirstOrDefault(c => c.Progress.DueAtUtc < nowUtc.AddMinutes(LookAheadMinutes));
        return new(next, reviews.Count + learning.Count, Math.Min(left, fresh.Count), fresh.Count);
    }

    /// <summary>The learner's own cards first, oldest first, then the starter cards.</summary>
    public static IEnumerable<Card> InOrder(IEnumerable<Card> cards) =>
        cards.OrderBy(c => c.IsStarter).ThenBy(c => c.AddedUtc).ThenBy(c => c.Position);
}
