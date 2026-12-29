using LanguageApp.Core;

namespace LanguageApp.Tests;

public class SchedulerTests
{
    static readonly DateTime Now = new(2026, 3, 10, 20, 0, 0, DateTimeKind.Utc);
    static readonly DateOnly Today = new(2026, 3, 11);     // already tomorrow where the learner is

    static Progress Answer(Progress p, Grade g) => Scheduler.Answer(p, g, Now, Today);
    static Progress Learning(int step, int interval = 0) => new() { State = CardState.Learning, Step = step, IntervalDays = interval, Repetitions = 1, FirstStudied = Today, DueAtUtc = Now };
    static Progress Review(int interval, double ease = 2.5) => new() { State = CardState.Review, IntervalDays = interval, Ease = ease, Repetitions = 5, FirstStudied = Today.AddDays(-30), DueOn = Today };

    static void IsLearning(Progress p, int step, int minutes)
    {
        Assert.Equal((CardState.Learning, step, Now.AddMinutes(minutes), null), (p.State, p.Step, p.DueAtUtc, p.DueOn));
    }
    static void IsReview(Progress p, int days)
    {
        Assert.Equal((CardState.Review, 0, days, Today.AddDays(days), null), (p.State, p.Step, p.IntervalDays, p.DueOn, p.DueAtUtc));
    }

    [Theory]
    [InlineData(Grade.Again, 0, 1)]
    [InlineData(Grade.Hard, 0, 6)]
    [InlineData(Grade.Good, 1, 10)]
    public void New_and_first_step_cards_stay_in_learning(Grade grade, int step, int minutes)
    {
        IsLearning(Answer(Progress.None, grade), step, minutes);
        IsLearning(Answer(Learning(0), grade), step, minutes);
    }

    [Theory]
    [InlineData(Grade.Again, 0, 1)]
    [InlineData(Grade.Hard, 1, 6)]
    public void Second_step_cards_can_stay_in_learning(Grade grade, int step, int minutes) =>
        IsLearning(Answer(Learning(1), grade), step, minutes);

    [Fact]
    public void Learning_cards_graduate_to_review()
    {
        IsReview(Answer(Progress.None, Grade.Easy), 4);
        IsReview(Answer(Learning(0), Grade.Easy), 4);
        IsReview(Answer(Learning(1), Grade.Good), 1);
        IsReview(Answer(Learning(1), Grade.Easy), 4);
    }

    [Theory]
    [InlineData(10, Grade.Hard, 12, 2.35)]
    [InlineData(10, Grade.Good, 25, 2.5)]
    [InlineData(10, Grade.Easy, 33, 2.65)]     // 10 × 2.5 × 1.3 = 32.5: rounds up, and uses the ease from before the change
    [InlineData(1, Grade.Hard, 2, 2.35)]
    public void Review_intervals_grow(int interval, Grade grade, int days, double ease)
    {
        var p = Answer(Review(interval), grade);
        IsReview(p, days);
        Assert.Equal(ease, p.Ease, 6);
    }

    [Theory]
    [InlineData(Grade.Hard, 2)]
    [InlineData(Grade.Good, 3)]
    [InlineData(Grade.Easy, 4)]
    public void Review_intervals_grow_by_a_minimum(Grade grade, int days) => IsReview(Answer(Review(1, 1.3), grade), days);

    [Fact]
    public void Forgetting_a_review_card_shrinks_its_interval_and_relearns_it()
    {
        var p = Answer(Review(20), Grade.Again);
        IsLearning(p, 1, 5);
        Assert.Equal((6, 1), (p.IntervalDays, p.Lapses));
        Assert.Equal(2.3, p.Ease, 6);
        Assert.Equal(1, Answer(Review(1), Grade.Again).IntervalDays);
    }

    [Fact]
    public void A_relearned_card_returns_to_its_reduced_interval()
    {
        IsReview(Answer(Learning(1, 6), Grade.Good), 6);
        IsReview(Answer(Learning(1, 6), Grade.Easy), 6);
        IsReview(Answer(Learning(1, 2), Grade.Easy), 4);
        var again = Answer(Learning(1, 6), Grade.Again);
        IsReview(Answer(Answer(again, Grade.Good), Grade.Good), 6);
    }

    [Fact]
    public void Ease_and_interval_have_limits()
    {
        Assert.Equal(1.3, Answer(Review(10, 1.3), Grade.Again).Ease);
        Assert.Equal(1.3, Answer(Review(10, 1.35), Grade.Hard).Ease);
        IsReview(Answer(Review(300), Grade.Good), 365);
        IsReview(Answer(Review(365), Grade.Hard), 365);
    }

    [Fact]
    public void Words_known_beforehand_are_checked_in_three_to_five_weeks()
    {
        IsReview(Scheduler.AlreadyKnown(Today), 21);
        IsReview(Scheduler.AlreadyKnown(Today, 13), 34);
        IsReview(Scheduler.AlreadyKnown(Today, 14), 21);
        Assert.NotEqual(Today, Scheduler.AlreadyKnown(Today).FirstStudied);     // leaves today's new cards alone
    }

    [Fact]
    public void Due_means_now_for_learning_and_today_for_review()
    {
        Assert.True(Scheduler.IsDue(Learning(0), Now, Today));
        Assert.False(Scheduler.IsDue(Learning(0), Now.AddMinutes(-1), Today));
        Assert.True(Scheduler.IsDue(Review(3), Now, Today));
        Assert.False(Scheduler.IsDue(Review(3), Now, Today.AddDays(-1)));
        Assert.False(Scheduler.IsDue(Progress.None, Now, Today));
    }

    [Fact]
    public void The_first_answer_is_dated_with_the_learners_own_day_and_kept()
    {
        var first = Answer(Progress.None, Grade.Good);
        Assert.Equal((1, Today), (first.Repetitions, first.FirstStudied));
        var second = Scheduler.Answer(first, Grade.Good, Now.AddDays(3), Today.AddDays(3));
        Assert.Equal((2, Today), (second.Repetitions, second.FirstStudied));
    }
}
