using LanguageApp.Core;

namespace LanguageApp.Tests;

public class LearningPathTests
{
    static readonly Progress Started = new() { State = CardState.Learning, Repetitions = 1 };
    int position;

    Card Make(string module, bool started = false, bool own = false, CardKind kind = CardKind.Word, string language = "bn") => new()
    { Id = Guid.NewGuid(), Language = language, Topic = module, Kind = kind, IsStarter = !own, Position = own ? 0 : position++, Progress = started ? Started : Progress.None };
    static string? Next(params Card[] cards) => LearningPath.Build(cards, ["bn"]).Next?.Name;

    [Fact]
    public void Modules_follow_the_starter_order_with_the_learners_own_last()
    {
        Card[] cards = [Make("Mine", own: true), Make("One"), Make("Two"), Make("One", own: true), Make("Other", language: "zh")];
        var path = LearningPath.Build(cards.Reverse(), ["bn"]);
        Assert.Equal(["One", "Two", "Mine"], path.Modules.Select(m => m.Name));
        Assert.Equal([false, false, true], path.Modules.Select(m => m.IsOwn));
    }

    [Fact]
    public void Words_and_sentences_are_listed_apart()
    {
        var module = LearningPath.Build([Make("One", started: true), Make("One", kind: CardKind.Sentence), Make("One")], ["bn"]).Modules.Single();
        Assert.Equal((2, 1, 3, 1, false), (module.Words.Count, module.Sentences.Count, module.Count, module.Started, module.IsFinished));
    }

    [Fact]
    public void The_next_module_is_the_first_one_until_something_is_started() => Assert.Equal("One", Next(Make("One"), Make("Two")));

    [Fact]
    public void A_finished_module_hands_over_to_the_one_after() => Assert.Equal("Two", Next(Make("One", true), Make("Two"), Make("Three")));

    [Fact]
    public void Skipping_ahead_moves_the_suggestion_along()
    {
        Assert.Equal("Two", Next(Make("One"), Make("Two", true), Make("Two"), Make("Three")));
        Assert.Equal("Three", Next(Make("One"), Make("Two", true), Make("Three")));
    }

    [Fact]
    public void At_the_end_it_goes_back_to_what_was_skipped()
    {
        Assert.Equal("One", Next(Make("One"), Make("Two", true)));
        Assert.Null(Next(Make("One", true), Make("Two", true)));
    }

    [Fact]
    public void Own_modules_are_never_suggested() => Assert.Equal("One", Next(Make("One"), Make("Mine", true, own: true), Make("Mine", own: true)));

    [Fact]
    public void Languages_share_a_module_but_not_their_progress()
    {
        Card With(Card c, string meaning) { c.Meaning = meaning; return c; }
        Card[] cards = [With(Make("One", true, language: "zh"), "dog"), With(Make("One"), "dog"), With(Make("Two"), "cat"), With(Make("Two", language: "zh"), "cat")];
        Assert.Equal("Two", LearningPath.Build(cards, ["zh"]).Next?.Name);
        Assert.Equal("One", LearningPath.Build(cards, ["bn"]).Next?.Name);
        var both = LearningPath.Build(cards, ["bn", "zh"]).Modules[0];
        Assert.Equal((1, 2, 1), (both.Words.Count, both.Count, both.Started));
    }

    [Fact]
    public void Entries_are_grouped_in_order_with_ungrouped_ones_last()
    {
        Entry In(string section) => new([new Card { Section = section }]);
        Assert.Equal([("Pets", 2), ("Farm", 1), ("", 1)], LearningPath.Sections([In("Pets"), In(""), In("Farm"), In("Pets")]).Select(g => (g.Name, g.Entries.Count)));
    }

    [Theory]
    [InlineData("dog", "dog", "dog")]
    [InlineData("to eat, to drink", "to eat, to drink", "to eat", "to drink")]
    [InlineData("he, she", "he, she", "he", "she")]
    [InlineData("brother", "brother", "older brother", "younger brother")]
    [InlineData("hello", "hello (Muslim greeting)", "hello (Hindu greeting)", "hello")]
    [InlineData("to the right / right side", "to the right", "right side")]
    public void An_entry_has_one_short_heading(string title, params string[] english) =>
        Assert.Equal(title, new Entry([.. english.Select(e => new Card { English = e })]).Title);

    [Fact]
    public void A_sentence_about_he_or_she_covers_he() =>
        Assert.Equal("He/She eats fish", new Entry([.. new[] { "He/She eats fish", "He eats fish" }.Select(e => new Card { English = e, Kind = CardKind.Sentence })]).Title);
}
