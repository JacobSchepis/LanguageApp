using System.Text.Json;
using System.Text.Json.Serialization;
using LanguageApp.Core;

namespace LanguageApp.Tests;

public class LessonTests
{
    static readonly DateTime Now = new(2026, 3, 10, 12, 0, 0, DateTimeKind.Utc);
    static readonly DateOnly Today = new(2026, 3, 10);
    static readonly string[] Both = ["bn", "zh"];

    record SourceMeaning(string Id, string Module, CardKind Kind, string English, SourceCard[] Cards, string[]? Also = null, bool Apart = false, string Section = "");
    record SourceCard(string Language, string Word, string Pronunciation, string? English = null, string[]? Also = null);

    /// <summary>The real starter content, because that is what lessons have to cope with.</summary>
    static List<Card> Content()
    {
        using var file = typeof(Api).Assembly.GetManifestResourceStream("starter-cards.json")!;
        var meanings = JsonSerializer.Deserialize<SourceMeaning[]>(file, new JsonSerializerOptions(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } })!;
        return [.. meanings.SelectMany(m => m.Cards.Select(c => new Card
        {
            Id = Guid.NewGuid(), Language = c.Language, Topic = m.Module, Section = m.Section, Kind = m.Kind, Meaning = m.Id, Word = c.Word, Pronunciation = c.Pronunciation, English = c.English ?? m.English,
            Accepted = string.Join('\n', c.Also ?? []), AcceptedEnglish = string.Join('\n', m.Also ?? []), Apart = m.Apart, IsStarter = true
        })).Select((c, i) => { c.Position = i; return c; })];
    }

    static Lesson Plan(List<Card> cards, string module, string[]? languages = null, Direction[]? directions = null, bool voice = true, int seed = 1) =>
        Plan(cards, new LessonScope(module), languages, directions, voice, seed);

    static Lesson Plan(List<Card> cards, LessonScope scope, string[]? languages = null, Direction[]? directions = null, bool voice = true, int seed = 1) =>
        LessonPlan.Build(cards, scope, languages ?? Both, directions ?? [.. Direction.Among(languages ?? Both)], _ => voice, Now, Today, new Random(seed));

    static List<Exercise> Exercises(Lesson lesson)
    {
        List<Exercise> list = [];
        while (lesson.Current is { } e) { list.Add(e); lesson.Next(true); }
        return list;
    }

    // Tiles

    [Theory]
    [InlineData("我喝茶", "wǒ hē chá", "我 喝 茶")]
    [InlineData("地铁站在哪儿？", "dìtiězhàn zài nǎr?", "地铁站 在 哪儿")]
    [InlineData("先吃饭，然后聊天", "xiān chīfàn, ránhòu liáotiān", "先 吃饭 然后 聊天")]
    [InlineData("女儿", "nǚ'ér", "女儿")]
    [InlineData("我喝茶", "", "我 喝 茶")]     // no pinyin: one tile a character
    public void Chinese_is_cut_into_words_by_its_pinyin(string text, string sound, string tiles) =>
        Assert.Equal(tiles, string.Join(' ', Tiles.Cut(text, sound, "zh").Select(t => t.Text)));

    [Fact]
    public void Other_languages_are_cut_at_spaces()
    {
        Assert.Equal([new("আমি", "ami"), new("চা", "cha"), new("খাই", "khai")], Tiles.Cut("আমি চা খাই", "ami cha khai", "bn"));
        Assert.Equal(["how", "are", "you"], Tiles.Cut("How are you? (polite)", "", "en").Select(t => t.Text));
        Assert.Equal("I", Tiles.Cut("I work", "", "en")[0].Text);
    }

    [Fact]
    public void Every_starter_sentence_can_be_cut_and_put_back_together()
    {
        foreach (var c in Content())
        {
            var tiles = Tiles.Cut(c.Word, c.Pronunciation, c.Language);
            Assert.True(tiles.All(t => t.Sound != ""), $"{c.Word} does not line up with {c.Pronunciation}");
            Assert.Equal(Mark.Right, new Marking(c.Language, [c.Word]).Check(string.Join(c.Language == "zh" ? "" : " ", tiles.Select(t => t.Text))));
            Assert.Equal(Mark.Right, new Marking("en", [.. Marking.EnglishOf(c)]).Check(string.Join(' ', Tiles.Cut(c.English, "", "en").Select(t => t.Text))));
        }
    }

    [Fact]
    public void Every_starter_word_is_in_a_small_group_and_groups_are_not_split()
    {
        foreach (var module in LearningPath.Build(Content(), Both).Modules)
        {
            Assert.All(LearningPath.Sections(module.Words), g => { Assert.NotEqual("", g.Name); Assert.InRange(g.Entries.Count, 2, 5); });
            Assert.Equal(LearningPath.Sections(module.Words).SelectMany(g => g.Entries), module.Words);
        }
    }

    // Marking

    static Mark English(string given, string english, CardKind kind = CardKind.Sentence) =>
        new Marking("en", [.. Marking.EnglishOf(new Card { English = english, Kind = kind })]).Check(given);

    [Theory]
    [InlineData("i dont eat meat", "I don't eat meat", Mark.Right)]
    [InlineData("its too spicy", "It's too spicy", Mark.Right)]
    [InlineData("I do not eat meat.", "I don't eat meat", Mark.Right)]
    [InlineData("dog is very big", "The dog is very big", Mark.Right)]
    [InlineData("she is my friend", "He/She is my friend", Mark.Right)]
    [InlineData("She is my friend", "He is my friend", Mark.Wrong)]
    [InlineData("he is my freind", "He is my friend", Mark.Slip)]
    [InlineData("", "He is my friend", Mark.Wrong)]
    public void English_sentences(string given, string english, Mark mark) => Assert.Equal(mark, English(given, english));

    [Theory]
    [InlineData("she", "he, she")]
    [InlineData("eat", "to eat, to drink")]
    [InlineData("grandfather", "grandfather (father's side)")]
    public void Any_part_of_a_words_English_will_do(string given, string english) => Assert.Equal(Mark.Right, English(given, english, CardKind.Word));

    [Theory]
    [InlineData("আমি চা খাই", Mark.Right)]
    [InlineData("ami cha khai", Mark.Right)]
    [InlineData("আমি চা পান করি", Mark.Right)]
    [InlineData("সে চা খায়", Mark.Wrong)]
    [InlineData("ami cha khay", Mark.Wrong)]     // a wrong ending is not a slip
    public void Bangla_by_script_sound_or_another_accepted_answer(string given, Mark mark)
    {
        var card = Content().Single(c => c.Word == "আমি চা খাই");
        Assert.Equal(mark, new Marking("bn", [.. Marking.WaysToWrite(card)]).Check(given));
    }

    [Theory]
    [InlineData("मैं चाय पीता हूँ", "मैं चाय पीता हूं", Mark.Right)]     // two ways to write the nasal sign
    [InlineData("मैं चाय पीता हूँ", "मैं चाय पीती हूँ", Mark.Right)]     // said by a woman
    [InlineData("मैं चाय पीता हूँ", "main chai pita hun", Mark.Right)]
    [InlineData("मैं चाय पीता हूँ", "main chaay peeti hoon", Mark.Right)]
    [InlineData("वह मछली खाता है", "woh machhli khata hai", Mark.Right)]
    [InlineData("वह मछली खाता है", "वह मछली खाते है", Mark.Wrong)]
    [InlineData("हिन्दी", "हिंदी", Mark.Right)]
    [InlineData("बाज़ार", "बाजार", Mark.Right)]
    [InlineData("आप", "aap", Mark.Right)]
    [InlineData("नहीं", "nahi", Mark.Right)]
    [InlineData("अच्छा", "accha", Mark.Right)]
    [InlineData("लड़का", "ladka", Mark.Right)]
    [InlineData("लड़का", "larki", Mark.Wrong)]     // a girl, not a slip
    [InlineData("अभ्यास करना", "abhyaas krna", Mark.Wrong)]
    [InlineData("परिवार", "parivaar", Mark.Right)]
    [InlineData("परिवार", "parvar", Mark.Slip)]
    public void Hindi_by_script_or_any_common_spelling(string word, string given, Mark mark)
    {
        var card = Content().Single(c => c.Word == word);
        Assert.Equal(mark, new Marking("hi", [.. Marking.WaysToWrite(card)]).Check(given));
    }

    [Fact]
    public void Gender_is_ignored_only_when_the_question_leaves_it_open()
    {
        Assert.Equal(Mark.Right, new Marking("zh", ["他吃鱼"], AnyGender: true).Check("她吃鱼"));
        Assert.Equal(Mark.Wrong, new Marking("zh", ["他吃鱼"]).Check("她吃鱼"));
    }

    [Theory]
    [InlineData("zh", "nǚ'ér", "nü er", Mark.Right)]
    [InlineData("zh", "mǐfàn", "mifan", Mark.Right)]
    [InlineData("zh", "mǐfàn", "米饭", Mark.Wrong)]     // that is the question, not its reading
    [InlineData("zh", "péngyou", "pengyuo", Mark.Wrong)]     // no slips: the sound is what is asked
    [InlineData("bn", "mangsho", "mangso", Mark.Right)]
    [InlineData("bn", "chhagol", "chagol", Mark.Right)]
    [InlineData("bn", "jaoa", "jawa", Mark.Right)]
    [InlineData("bn", "biral", "beeral", Mark.Right)]
    [InlineData("bn", "biral", "kukur", Mark.Wrong)]
    [InlineData("hi", "voh", "woh", Mark.Right)]
    [InlineData("hi", "laṛkā", "larkee", Mark.Wrong)]
    public void Readings_go_by_sound(string language, string sound, string given, Mark mark) =>
        Assert.Equal(mark, new Marking(language, [sound], Reading: true).Check(given));

    [Fact]
    public void Reading_is_chosen_while_new_and_typed_afterwards()
    {
        var cards = Content();
        List<Exercise> Reads(params string[] languages) => [.. Exercises(Plan(cards, "Food", languages)).Where(e => e.Kind == ExerciseKind.Read)];
        Assert.Equal([4, 4], Reads("zh").Select(e => e.Options.Count));
        Assert.Equal(["bn", "zh"], Reads("bn", "zh").Select(e => e.Tests.Language).Order());
        foreach (var c in cards) c.Progress = Scheduler.AlreadyKnown(Today);
        Assert.Equal([0, 0], Reads("zh").Select(e => e.Options.Count));
        foreach (var c in cards) c.Pronunciation = "";
        Assert.Empty(Reads("zh"));     // the learner's own words may have none
    }

    // Plans

    [Fact]
    public void Every_module_gives_sound_exercises_in_every_mix()
    {
        var cards = Content();
        HashSet<(ExerciseKind, string)> seen = [];
        foreach (var module in cards.Select(c => c.Topic).Distinct())
            foreach (var languages in new string[][] { ["bn"], ["hi"], ["zh"], Both, ["bn", "hi"], Card.Languages })
                for (var seed = 0; seed < 5; seed++)
                {
                    var exercises = Exercises(Plan(cards, module, languages, seed: seed));
                    Assert.InRange(exercises.Count, 9, 22);
                    foreach (var e in exercises)
                    {
                        seen.Add((e.Kind, e.Direction.Key));
                        Assert.Contains(e.Tests.Language, languages);
                        Assert.Equal(module, e.Tests.Topic);
                        if (e.Kind == ExerciseKind.Match)
                        {
                            Assert.InRange(e.Pairs.Count, 3, 5);
                            Assert.Equal(e.Pairs.Count, e.Pairs.Select(p => p.Left.Text).Distinct().Count());
                            Assert.Equal(e.Pairs.Count, e.Pairs.Select(p => p.Right.Text).Distinct().Count());
                            continue;
                        }
                        Assert.Equal(Mark.Right, e.Marking.Check(e.Answer.Text));
                        if (e.Kind == ExerciseKind.Read) Assert.Equal("", e.Prompt.Sound);     // it would give the answer away
                        if (e.Kind is ExerciseKind.Choose or ExerciseKind.Read)
                        {
                            Assert.Equal(4, e.Options.Count);
                            Assert.Single(e.Options, o => e.Marking.Check(o.Text) != Mark.Wrong);
                        }
                        if (e.Kind is ExerciseKind.Build or ExerciseKind.Listen)
                        {
                            var needed = Tiles.Cut(e.Answer.Text, e.Answer.Sound, e.Answer.Language);
                            Assert.Equal(needed.Count + 3, e.Tiles.Count);
                            Assert.All(needed.GroupBy(t => t.Text), g => Assert.Equal(g.Count(), e.Tiles.Count(t => t.Text == g.Key)));
                        }
                    }
                }
        foreach (var d in Direction.Among(Card.Languages))
            foreach (var kind in new[] { ExerciseKind.Choose, ExerciseKind.Match, ExerciseKind.Build, ExerciseKind.Type })
                Assert.Contains((kind, d.Key), seen);
        Assert.Contains((ExerciseKind.Listen, "zh-zh"), seen);
        Assert.Contains((ExerciseKind.Read, "zh-zh"), seen);
        Assert.Contains((ExerciseKind.Read, "bn-bn"), seen);
        Assert.Contains((ExerciseKind.Read, "hi-hi"), seen);
    }

    [Fact]
    public void There_is_an_example_of_every_kind_in_every_language()
    {
        var cards = Content();
        foreach (var languages in new string[][] { ["bn"], ["hi"], ["zh"], Both, ["bn", "hi"], Card.Languages })
            foreach (var kind in Enum.GetValues<ExerciseKind>())
                for (var seed = 0; seed < 10; seed++)
                    Assert.Equal(kind, LessonPlan.Example(kind, cards, languages, new Random(seed))?.Kind);
        Assert.Equal(4, LessonPlan.Example(ExerciseKind.Read, cards, Both, new Random(1), choices: true)!.Options.Count);
        Assert.Empty(LessonPlan.Example(ExerciseKind.Read, cards, Both, new Random(1))!.Options);
        Assert.Null(LessonPlan.Example(ExerciseKind.Match, [], Both, new Random(1)));
    }

    [Fact]
    public void Only_the_chosen_directions_are_used()
    {
        var exercises = Exercises(Plan(Content(), "Food", directions: [new("bn", "zh")], voice: false));
        Assert.NotEmpty(exercises);
        Assert.All(exercises.Where(e => e.Kind != ExerciseKind.Read), e => Assert.Equal(("bn-zh", "zh"), (e.Direction.Key, e.Tests.Language)));
        Assert.Empty(Exercises(Plan(Content(), "Food", directions: [])));
        Assert.Empty(Exercises(Plan(Content(), "Nowhere")));
    }

    [Fact]
    public void Meanings_that_differ_are_not_translated_straight_across()
    {
        var cards = Content();
        for (var seed = 0; seed < 20; seed++)
            Assert.All(Exercises(Plan(cards, "At the market", directions: [new("bn", "zh"), new("zh", "bn")], voice: false, seed: seed)), e => Assert.False(e.Tests.Apart && e.Kind != ExerciseKind.Read));
    }

    [Fact]
    public void Translations_accept_what_the_question_leaves_open_and_no_more()
    {
        var cards = Content();
        foreach (var c in cards) c.Progress = Scheduler.AlreadyKnown(Today);     // so that lessons draw on every word, not only the first
        List<Exercise> Asked(string module, string prompt) => [.. Enumerable.Range(0, 60).SelectMany(seed => Exercises(Plan(cards, module, directions: [new("bn", "zh")], voice: false, seed: seed)))
            .Where(e => e.Kind is not (ExerciseKind.Match or ExerciseKind.Read) && e.Prompt.Text == prompt)];
        Assert.All(Asked("Family", "ভাই"), e => Assert.Equal((Mark.Right, Mark.Right, Mark.Wrong), (e.Marking.Check("哥哥"), e.Marking.Check("弟弟"), e.Marking.Check("姐姐"))));
        Assert.NotEmpty(Asked("Family", "ভাই"));
        Assert.All(Asked("Greetings", "তুমি"), e => Assert.Equal((Mark.Right, Mark.Wrong), (e.Marking.Check("你"), e.Marking.Check("您"))));
        Assert.NotEmpty(Asked("Greetings", "তুমি"));
    }

    [Fact]
    public void A_lesson_can_keep_to_one_group()
    {
        var cards = Content();
        foreach (var group in LearningPath.Build(cards, Card.Languages).Modules.SelectMany(m => LearningPath.Sections(m.Words).Select(g => (Module: m.Name, g.Name))))
            foreach (var languages in new string[][] { ["hi"], Both })
            {
                var exercises = Exercises(Plan(cards, new LessonScope(group.Module, group.Name), languages));
                Assert.InRange(exercises.Count, 6, 20);
                Assert.All(exercises.SelectMany(e => e.Pairs.Select(p => p.Tests).Append(e.Tests)), c => Assert.Equal((group.Module, group.Name), (c.Topic, c.Section)));
            }
        foreach (var module in cards.Select(c => c.Topic).Distinct())
        {
            var exercises = Exercises(Plan(cards, new LessonScope(module, SentencesOnly: true), ["zh"]));
            Assert.InRange(exercises.Count, 4, 12);
            Assert.All(exercises, e => Assert.Equal((module, CardKind.Sentence), (e.Tests.Topic, e.Tests.Kind)));
        }
    }

    [Fact]
    public void Practice_brings_back_what_is_due_from_any_module_and_nothing_new()
    {
        var cards = Content();
        Assert.Empty(Exercises(Plan(cards, LessonScope.Practice)));
        Progress Known(int due) => Scheduler.AlreadyKnown(Today) with { DueOn = Today.AddDays(due) };
        foreach (var c in cards.Where(c => c.Kind == CardKind.Word && c.Language == "zh" && c.Topic is "Animals" or "Food" or "Time")) c.Progress = Known(9);
        string[] due = ["狗", "鱼", "现在"];
        foreach (var c in cards.Where(c => due.Contains(c.Word))) c.Progress = Known(0);
        for (var seed = 0; seed < 10; seed++)
        {
            var lesson = Plan(cards, LessonScope.Practice, seed: seed);
            Assert.Empty(lesson.NewWords);
            var exercises = Exercises(lesson);
            Assert.All(exercises.SelectMany(e => e.Pairs.Select(p => p.Tests).Append(e.Tests)), c => Assert.NotEqual(CardState.New, c.Progress.State));
            Assert.All(due, w => Assert.Contains(exercises, e => e.Kind == ExerciseKind.Choose && e.Tests.Word == w));
            Assert.All(exercises.Where(e => e.Kind == ExerciseKind.Choose), e => Assert.Equal(4, e.Options.Count));
        }
    }

    [Fact]
    public void New_words_are_introduced_and_known_ones_are_not()
    {
        var cards = Content();
        var lesson = Plan(cards, "Animals", ["zh"]);
        Assert.Equal(["狗", "猫", "牛", "山羊", "鸟"], lesson.NewWords.Select(c => c.Word));
        foreach (var c in cards.Where(c => c.Topic == "Animals")) c.Progress = Scheduler.AlreadyKnown(Today);
        Assert.Empty(Plan(cards, "Animals", ["zh"]).NewWords);
    }

    [Fact]
    public void A_missed_exercise_returns_at_the_end()
    {
        var lesson = Plan(Content(), "Food");
        var first = lesson.Current!;
        lesson.Miss(first.Tests);
        lesson.Next(false);
        Assert.Equal(0, lesson.Done);
        for (var i = 1; i < lesson.Total; i++) lesson.Next(true);
        Assert.Same(first, lesson.Current);
        lesson.Next(true);
        Assert.Null(lesson.Current);
        Assert.Equal([first.Tests], lesson.Missed);
        lesson.Forgive(first.Tests);
        Assert.Empty(lesson.Missed);
    }

    [Fact]
    public void Listening_can_be_dropped_from_a_lesson_under_way()
    {
        var lesson = Plan(Content(), "Food", ["zh"]);
        var total = lesson.Total;
        while (lesson.Current!.Kind != ExerciseKind.Listen) lesson.Next(true);
        var done = lesson.Done;
        lesson.Drop(ExerciseKind.Listen);
        Assert.Equal((total - 1, done), (lesson.Total, lesson.Done));
        Assert.Empty(lesson.Missed);
        Assert.DoesNotContain(Exercises(lesson), e => e.Kind == ExerciseKind.Listen);
    }

    [Fact]
    public void Exercises_count_towards_the_schedule_without_rushing_it()
    {
        Progress After(Progress p, bool right, bool missed = false) => Scheduler.AfterExercise(p, right, missed, Now, Today);
        Assert.Equal(1, After(After(Progress.None, true), true).IntervalDays);
        var due = new Progress { State = CardState.Review, IntervalDays = 10, Repetitions = 3, FirstStudied = Today.AddDays(-20), DueOn = Today };
        Assert.Equal(25, After(due, true).IntervalDays);
        Assert.Equal(CardState.Learning, After(due, false).State);
        var early = due with { DueOn = Today.AddDays(5) };
        Assert.Equal(early, After(early, true));
        var missedEarly = After(early, false);
        Assert.Equal((Today, 10, 0), (missedEarly.DueOn, missedEarly.IntervalDays, missedEarly.Lapses));
        Assert.Equal(missedEarly, After(missedEarly, true, missed: true));     // the second try earns nothing
    }
}
