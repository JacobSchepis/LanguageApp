using LanguageApp.Core;

namespace LanguageApp.Tests;

public class LessonRunTests
{
    static Card Water() => new() { Id = Guid.NewGuid(), Language = "zh", Word = "水", Pronunciation = "shuǐ", English = "water" };

    static Exercise Ask(Card card, ExerciseKind kind = ExerciseKind.Type) =>
        new(kind, new(Direction.English, "zh"), card, new(card.English, "", Direction.English), new(card.Word, card.Pronunciation, "zh"), new("zh", [card.Word]));

    static LessonRun Run(params Exercise[] exercises) => new(new([], exercises));

    [Fact]
    public void A_miss_comes_back_and_is_remembered()
    {
        var card = Water();
        var run = Run(Ask(card));
        Assert.Equal(new Outcome(card, false, false), run.Answer("火", Mark.Wrong));
        Assert.Null(run.Answer("水", Mark.Right));     // already marked
        run.Next();
        Assert.Equal((1, null, ""), (run.Turn, run.Result, run.Given));
        Assert.Equal(new Outcome(card, true, true), run.Answer("水", Mark.Right));
        run.Next();
        Assert.Null(run.Current);
        Assert.Equal([card], run.Lesson.Missed);
    }

    [Fact]
    public void Nothing_moves_on_before_an_answer()
    {
        var run = Run(Ask(Water()));
        run.Next();
        Assert.NotNull(run.Current);
        Assert.Equal(0, run.Turn);
    }

    [Fact]
    public void A_disputed_answer_counts_as_right()
    {
        var run = Run(Ask(Water()));
        run.Answer("白水", Mark.Wrong);
        var disputed = run.Dispute();
        Assert.Equal(("白水", false), (disputed!.Given, disputed.MissedBefore));
        Assert.Null(run.Current);
        Assert.Empty(run.Lesson.Missed);
    }

    /// <summary>Make sentences used to forget the earlier miss, and lessons did not.</summary>
    [Fact]
    public void A_dispute_does_not_take_back_an_earlier_miss()
    {
        var card = Water();
        var run = Run(Ask(card));
        run.Answer("", Mark.Wrong);
        run.Next();
        run.Answer("白水", Mark.Wrong);
        Assert.True(run.Dispute()!.MissedBefore);
        Assert.Null(run.Current);
        Assert.True(run.Lesson.HasMissed(card));
    }

    [Theory]
    [InlineData(ExerciseKind.Type, "x", Mark.Wrong, true)]
    [InlineData(ExerciseKind.Build, "x", Mark.Wrong, true)]
    [InlineData(ExerciseKind.Read, "x", Mark.Wrong, true)]
    [InlineData(ExerciseKind.Choose, "x", Mark.Wrong, false)]
    [InlineData(ExerciseKind.Listen, "x", Mark.Wrong, false)]
    [InlineData(ExerciseKind.Type, "", Mark.Wrong, false)]     // "I don't know"
    [InlineData(ExerciseKind.Type, "x", Mark.Slip, false)]
    public void Only_a_wrong_answer_of_ones_own_can_be_disputed(ExerciseKind kind, string given, Mark mark, bool can)
    {
        var run = Run(Ask(Water(), kind));
        run.Answer(given, mark);
        Assert.Equal(can, run.CanDispute);
    }

    [Fact]
    public void A_reading_chosen_from_four_cannot_be_disputed()
    {
        var run = Run(Ask(Water(), ExerciseKind.Read) with { Options = [new("shuǐ", "", "zh"), new("huǒ", "", "zh")] });
        run.Answer("huǒ", Mark.Wrong);
        Assert.False(run.CanDispute);
    }

    [Fact]
    public void Matching_is_counted_by_the_pair()
    {
        var (card, other) = (Water(), Water());
        var run = Run(Ask(card, ExerciseKind.Match));
        Assert.Equal(new Outcome(other, false, false), run.Count(other, false));
        Assert.Null(run.Answer("", Mark.Right));
        run.Next();
        Assert.Null(run.Current);
        Assert.Equal([other], run.Lesson.Missed);
    }

    [Fact]
    public void Dropping_exercises_opens_the_next_one()
    {
        var kept = Ask(Water());
        var run = Run(Ask(Water(), ExerciseKind.Listen), kept, Ask(Water(), ExerciseKind.Listen));
        run.Answer("火", Mark.Wrong);
        run.Drop(e => e.Kind == ExerciseKind.Listen);
        Assert.Same(kept, run.Current);
        Assert.Equal((1, null, ""), (run.Lesson.Total, run.Result, run.Given));
    }
}
