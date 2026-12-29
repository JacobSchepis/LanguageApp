using LanguageApp.Core;

namespace LanguageApp.Tests;

public class ReviewRoundTests
{
    static readonly Guid A = Guid.NewGuid(), B = Guid.NewGuid(), C = Guid.NewGuid();

    [Fact]
    public void Known_words_are_asked_once_in_order()
    {
        var round = new ReviewRound([A, B]);
        Assert.Equal((2, 2, A), (round.Total, round.Left, round.Current));
        round.Answer(A, true);
        Assert.Equal((2, 1, B), (round.Total, round.Left, round.Current));
        round.Answer(B, true);
        Assert.Null(round.Current);
        Assert.Empty(round.Missed);
    }

    [Fact]
    public void A_missed_word_comes_back_until_it_is_known()
    {
        var round = new ReviewRound([A, B, C]);
        round.Answer(A, false);
        List<Guid?> asked = [];
        while (round.Current is { } id) { asked.Add(id); round.Answer(id, id != A || asked.Count > 3); }
        Assert.Equal([B, C, A, A], asked);
        Assert.Equal([A], round.Missed);
        Assert.Equal(3, round.Total);
    }

    [Fact]
    public void A_card_can_be_answered_along_with_the_current_one()
    {
        var round = new ReviewRound([A, B, C]);
        round.Answer(A, true);
        round.Answer(C, false);     // asked together with A
        Assert.Equal((B, 2, true, false), (round.Current, round.Left, round.IsWaiting(C), round.IsWaiting(A)));
        round.Answer(B, true);
        Assert.Equal(C, round.Current);
    }

    [Fact]
    public void Empty_rounds_and_deleted_words_are_harmless()
    {
        var empty = new ReviewRound([]);
        empty.Answer(A, false);
        Assert.Null(empty.Current);
        var round = new ReviewRound([A, B]);
        round.Skip(A);
        Assert.Equal(B, round.Current);
        Assert.Empty(round.Missed);
    }
}
