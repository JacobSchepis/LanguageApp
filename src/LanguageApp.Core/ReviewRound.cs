namespace LanguageApp.Core;

/// <summary>
/// One pass through a list of cards, whenever the learner wants. A missed card goes to the back and returns until it is known.
/// Practice only: the spaced-repetition schedule is not touched.
/// </summary>
public sealed class ReviewRound
{
    readonly List<Guid> waiting;
    readonly HashSet<Guid> missed = [];

    /// <param name="cards">In the order to ask them.</param>
    public ReviewRound(IEnumerable<Guid> cards)
    {
        waiting = [.. cards.Distinct()];
        Total = waiting.Count;
    }

    public int Total { get; }
    public int Left => waiting.Count;
    /// <summary>The card to ask now, or null when the round is over.</summary>
    public Guid? Current => waiting.Count > 0 ? waiting[0] : null;
    /// <summary>Cards missed at least once in this round.</summary>
    public IReadOnlyCollection<Guid> Missed => missed;

    /// <summary>Any waiting card can be answered, because a card may be asked along with the current one.</summary>
    public bool IsWaiting(Guid id) => waiting.Contains(id);

    public void Answer(Guid id, bool knewIt)
    {
        if (!waiting.Remove(id) || knewIt) return;
        missed.Add(id);
        waiting.Add(id);
    }

    /// <summary>Drops a card without an answer, because it no longer exists.</summary>
    public void Skip(Guid id) => waiting.Remove(id);
}
