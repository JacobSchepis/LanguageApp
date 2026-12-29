using LanguageApp.Core;

namespace LanguageApp.Tests;

public class StudyQueueTests
{
    static readonly DateTime Now = new(2026, 3, 10, 12, 0, 0, DateTimeKind.Utc);
    static readonly DateOnly Today = new(2026, 3, 10);
    int position;

    Card Make(string word, Progress? p = null, string topic = "Food", bool own = false, int added = 0, string language = "bn") => new()
    { Id = Guid.NewGuid(), Word = word, Language = language, Topic = topic, IsStarter = !own, Position = position++, AddedUtc = Now.AddMinutes(added), Progress = p ?? Progress.None };
    static Progress Learning(int dueInMinutes) => new() { State = CardState.Learning, Repetitions = 1, FirstStudied = Today.AddDays(-1), DueAtUtc = Now.AddMinutes(dueInMinutes) };
    static Progress Review(int dueInDays, int firstDaysAgo = 9) => new() { State = CardState.Review, Repetitions = 1, IntervalDays = 3, FirstStudied = Today.AddDays(-firstDaysAgo), DueOn = Today.AddDays(dueInDays) };
    static StudyQueue Queue(IEnumerable<Card> cards, int allowance = 10, string topic = "") => StudyQueue.Build(cards, ["bn"], topic, _ => allowance, Now, Today);

    [Fact]
    public void Cards_come_in_the_agreed_order()
    {
        List<Card> cards = [Make("soon", Learning(19)), Make("new"), Make("due today", Review(0)), Make("overdue", Review(-3)), Make("learning", Learning(0)), Make("tomorrow", Review(1)), Make("later", Learning(21))];
        foreach (var expected in new[] { "learning", "overdue", "due today", "new", "soon" })
        {
            var next = Queue(cards).Next;
            Assert.Equal(expected, next?.Word);
            cards.Remove(next!);
        }
        Assert.Null(Queue(cards).Next);
    }

    [Fact]
    public void Own_cards_come_before_starter_cards_oldest_first()
    {
        List<Card> cards = [Make("starter 1"), Make("starter 2"), Make("own late", own: true, added: 5), Make("own early", own: true, added: 1)];
        foreach (var expected in new[] { "own early", "own late", "starter 1", "starter 2" })
        {
            var next = Queue(cards).Next!;
            Assert.Equal(expected, next.Word);
            cards.Remove(next);
        }
    }

    [Fact]
    public void New_cards_stop_at_the_daily_allowance()
    {
        List<Card> cards = [Make("a", Review(4, firstDaysAgo: 0)), Make("b", Review(4, firstDaysAgo: 1)), Make("c"), Make("d")];
        Assert.Equal((1, 2), (Queue(cards, 2).NewToday, Queue(cards, 2).NewLeft));
        Assert.Equal("c", Queue(cards, 2).Next?.Word);
        Assert.Null(Queue(cards, 1).Next);
        Assert.Equal(0, Queue(cards, 0).NewToday);
    }

    [Fact]
    public void The_allowance_is_shared_by_topics_but_not_by_languages()
    {
        var started = Review(4, firstDaysAgo: 0);
        List<Card> cards = [Make("a", started, topic: "People"), Make("b", started, language: "zh"), Make("c"), Make("d")];
        Assert.Equal(1, Queue(cards, 2, "Food").NewToday);
    }

    [Fact]
    public void A_topic_or_language_filters_every_kind_of_card()
    {
        List<Card> cards = [Make("a", Learning(0), topic: "People"), Make("b", Review(0), language: "zh"), Make("c")];
        var q = Queue(cards, topic: "Food");
        Assert.Equal(("c", 0), (q.Next?.Word, q.ToReview));
    }

    static StudyQueue Mixed(IEnumerable<Card> cards, int bangla, int mandarin) => StudyQueue.Build(cards, ["bn", "zh"], "", l => l == "bn" ? bangla : mandarin, Now, Today);

    [Fact]
    public void Languages_can_be_mixed_and_each_keeps_its_own_allowance()
    {
        List<Card> cards = [Make("bn 1"), Make("zh 1", language: "zh"), Make("bn 2"), Make("zh 2", language: "zh"), Make("zh done", Review(4, firstDaysAgo: 0), language: "zh")];
        Assert.Equal("bn 1", Mixed(cards, 1, 2).Next?.Word);
        Assert.Equal("zh 1", Mixed(cards, 0, 2).Next?.Word);
        Assert.Equal((2, 4), (Mixed(cards, 1, 2).NewToday, Mixed(cards, 1, 2).NewLeft));     // one Mandarin card was already started today
        Assert.Null(Mixed(cards, 0, 1).Next);
    }

    [Fact]
    public void Partners_say_the_same_in_another_language()
    {
        Card With(Card c, string meaning) { c.Meaning = meaning; return c; }
        var brother = With(Make("ভাই"), "brother");
        var older = With(Make("哥哥", language: "zh"), "brother");
        var younger = With(Make("弟弟", language: "zh"), "brother");
        var sister = With(Make("姐姐", language: "zh"), "sister");
        var alone = Make("alone");
        Card[] all = [younger, sister, older, brother, alone, Make("alone too", language: "zh")];
        Assert.Equal([brother, older, younger], StudyQueue.WithPartners(brother, all));
        Assert.Equal([brother, older], StudyQueue.WithPartners(older, all));     // 弟弟 has a turn of its own
        Assert.Equal([alone], StudyQueue.WithPartners(alone, all));
    }
}
