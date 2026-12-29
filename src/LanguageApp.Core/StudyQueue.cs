namespace LanguageApp.Core;

/// <param name="Next">The card to show now, or null when there is nothing left for the moment.</param>
/// <param name="ToReview">Learning cards and reviews due today.</param>
/// <param name="NewToday">New cards still allowed today.</param>
/// <param name="NewLeft">New cards in total, allowed or not.</param>
public sealed record StudyQueue(Card? Next, int ToReview, int NewToday, int NewLeft)
{
    const int LookAheadMinutes = 20;

    /// <param name="languages">One language, or several mixed together.</param>
    /// <param name="module">Empty for every module.</param>
    /// <param name="allowance">New cards allowed today in a language, across all modules.</param>
    public static StudyQueue Build(IEnumerable<Card> cards, IReadOnlyCollection<string> languages, string module, Func<string, int> allowance, DateTime nowUtc, DateOnly today)
    {
        var spoken = cards.Where(c => languages.Contains(c.Language)).ToList();
        var chosen = module == "" ? spoken : spoken.Where(c => c.Topic == module).ToList();

        var learning = chosen.Where(c => c.Progress.State == CardState.Learning).OrderBy(c => c.Progress.DueAtUtc).ToList();
        var reviews = chosen.Where(c => c.Progress.State == CardState.Review && c.Progress.DueOn <= today).OrderBy(c => c.Progress.DueOn).ToList();
        var fresh = InOrder(chosen.Where(c => c.Progress.State == CardState.New)).ToList();
        var left = languages.ToDictionary(l => l, l => Math.Max(0, allowance(l) - spoken.Count(c => c.Language == l && c.Progress.FirstStudied == today)));

        var next = learning.FirstOrDefault(c => c.Progress.DueAtUtc <= nowUtc)
            ?? reviews.FirstOrDefault()
            ?? fresh.FirstOrDefault(c => left[c.Language] > 0)
            ?? learning.FirstOrDefault(c => c.Progress.DueAtUtc < nowUtc.AddMinutes(LookAheadMinutes));
        return new(next, reviews.Count + learning.Count, left.Sum(l => Math.Min(l.Value, fresh.Count(c => c.Language == l.Key))), fresh.Count);
    }

    /// <summary>The learner's own cards first, oldest first, then the starter cards in path order.</summary>
    public static IEnumerable<Card> InOrder(IEnumerable<Card> cards) =>
        cards.OrderBy(c => c.IsStarter).ThenBy(c => c.IsStarter ? default : c.AddedUtc).ThenBy(c => c.Position);

    /// <summary>The card together with those that say the same in another language, in a steady language order.</summary>
    /// <param name="others">Cards that may be asked along with it.</param>
    public static List<Card> WithPartners(Card card, IEnumerable<Card> others) =>
        [.. others.Where(c => card.Meaning != "" && c.Meaning == card.Meaning && c.Language != card.Language)
            .Append(card).OrderBy(c => c.Language, StringComparer.Ordinal).ThenBy(c => c.Position)];
}
