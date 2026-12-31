using System.Net;
using System.Net.Http.Json;
using LanguageApp.Core;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;

namespace LanguageApp.Tests;

/// <summary>The real server on a throwaway SQLite file.</summary>
public sealed class ApiTests : IDisposable
{
    readonly string file = Path.Combine(Path.GetTempPath(), $"languageapp-test-{Guid.NewGuid():N}.db");
    readonly WebApplicationFactory<Program> app;
    readonly HttpClient http;

    public ApiTests() { app = Start(); http = app.CreateClient(); }
    WebApplicationFactory<Program> Start() => new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.UseSetting("ConnectionStrings:Database", $"Data Source={file}")
        .UseSetting("Claude:ApiKey", ""));     // never the real one, which costs money
    public void Dispose() { app.Dispose(); SqliteConnection.ClearAllPools(); File.Delete(file); }

    async Task<List<Card>> Cards(HttpClient? client = null) => (await (client ?? http).GetFromJsonAsync<List<Card>>("/api/cards"))!;
    static readonly CardText Tea = new("bn", "My cards", "চা", "cha", "tea");

    [Fact]
    public async Task Starter_cards_are_there_and_new()
    {
        var cards = await Cards();
        Assert.Equal((277, 279, 283), (cards.Count(c => c.Language == "bn"), cards.Count(c => c.Language == "hi"), cards.Count(c => c.Language == "zh")));
        Assert.All(cards, c => Assert.Equal(Progress.None, c.Progress));
    }

    [Fact]
    public async Task Every_starter_meaning_comes_in_every_language()
    {
        var meanings = (await Cards()).GroupBy(c => c.Meaning).ToList();
        Assert.Equal(273, meanings.Count);
        Assert.All(meanings, m => Assert.Equal(Card.Languages, m.Select(c => c.Language).Distinct().Order()));
        Assert.All(meanings, m => Assert.Single(m.Select(c => (c.Topic, c.Kind)).Distinct()));
    }

    [Fact]
    public async Task Progress_survives_a_restart_and_deleted_starter_cards_stay_deleted()
    {
        var cards = await Cards();
        var now = new DateTime(2026, 3, 10, 12, 0, 0, DateTimeKind.Utc);
        var learning = Scheduler.Answer(Progress.None, Grade.Good, now, new(2026, 3, 11));
        var review = Scheduler.Answer(Progress.None, Grade.Easy, now, new(2026, 3, 11));
        (await http.PutAsJsonAsync($"/api/cards/{cards[0].Id}/progress", new SaveProgress(learning, 0))).EnsureSuccessStatusCode();
        (await http.PutAsJsonAsync($"/api/cards/{cards[1].Id}/progress", new SaveProgress(review, 0))).EnsureSuccessStatusCode();
        (await http.DeleteAsync($"/api/cards/{cards[2].Id}")).EnsureSuccessStatusCode();

        using var restarted = Start();
        var after = await Cards(restarted.CreateClient());
        Assert.Equal(838, after.Count);
        var saved = after.Single(c => c.Id == cards[0].Id);
        Assert.Equal((learning, 1, DateTimeKind.Utc), (saved.Progress, saved.Version, saved.Progress.DueAtUtc!.Value.Kind));
        Assert.Equal(review, after.Single(c => c.Id == cards[1].Id).Progress);
    }

    [Fact]
    public async Task New_starter_content_reaches_an_old_database_without_losing_anything()
    {
        var before = await Cards();
        Card Named(string word) => before.Single(c => c.Word == word);
        var progress = Scheduler.Answer(Progress.None, Grade.Easy, DateTime.UtcNow, new(2026, 3, 11));
        (await http.PutAsJsonAsync($"/api/cards/{Named("চা").Id}/progress", new SaveProgress(progress, 0))).EnsureSuccessStatusCode();
        (await http.PostAsJsonAsync("/api/cards", new[] { new CardText("bn", "My words", "চা", "cha", "my own tea") })).EnsureSuccessStatusCode();

        // Turn it into a first-edition database in which the learner had deleted one card.
        using (var db = new SqliteConnection($"Data Source={file}"))
        {
            db.Open();
            using var sql = db.CreateCommand();
            sql.CommandText = """
                UPDATE Settings SET ContentVersion = 1;
                UPDATE Cards SET Accepted = 'আমার উত্তর', AcceptedEnglish = '' WHERE Word = 'আমি চা খাই';
                DELETE FROM Cards WHERE Word IN ('ধীরে', 'লবণ', 'কুকুর') OR Language = 'hi';
                UPDATE Cards SET Meaning = '', Note = '', Section = '';
                UPDATE Cards SET English = 'spicy, hot' WHERE Word = 'ঝাল';
                UPDATE Cards SET English = 'my wording' WHERE Word = '慢';
                UPDATE Cards SET Topic = 'Food', Position = 40 WHERE Word = 'চা' AND IsStarter;
                """;     // ধীরে came with the second edition and কুকুর with the third; লবণ was there from the start
            sql.ExecuteNonQuery();
        }

        using var upgraded = Start();
        var after = await Cards(upgraded.CreateClient());
        var tea = after.Single(c => c.Word == "চা" && c.IsStarter);
        Assert.Equal((Named("চা").Id, "Tea and taste", progress), (tea.Id, tea.Topic, tea.Progress));
        Assert.Equal(("tea", true), (tea.Meaning, tea.Note != ""));
        Assert.Equal("On the table", tea.Section);
        Assert.Equal("spicy", after.Single(c => c.Word == "ঝাল").English);
        Assert.Equal("my wording", after.Single(c => c.Word == "慢").English);
        Assert.Contains(after, c => c.Word == "কুকুর");
        Assert.Equal(279, after.Count(c => c.Language == "hi" && c.Meaning != "" && c.Progress == Progress.None));
        var drink = after.Single(c => c.Word == "আমি চা খাই");
        Assert.Contains("আমার উত্তর", drink.Accepted);     // the learner's own answer is kept beside ours
        Assert.Contains("আমি চা পান করি", drink.Accepted);
        Assert.Equal("My words", after.Single(c => c.Word == "চা" && !c.IsStarter).Topic);
        Assert.Contains(after, c => c.Word == "ধীরে");
        Assert.DoesNotContain(after, c => c.Word == "লবণ");
    }

    [Fact]
    public async Task A_stale_device_cannot_overwrite_newer_progress()
    {
        var card = (await Cards())[0];
        var p = Scheduler.Answer(Progress.None, Grade.Good, DateTime.UtcNow, new(2026, 3, 11));
        var url = $"/api/cards/{card.Id}/progress";
        Assert.Equal(HttpStatusCode.OK, (await http.PutAsJsonAsync(url, new SaveProgress(p, 0))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await http.PutAsJsonAsync(url, new SaveProgress(p, 0))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await http.PutAsJsonAsync(url, new SaveProgress(Progress.None, 1))).StatusCode);   // undo
        Assert.Equal(HttpStatusCode.NotFound, (await http.PutAsJsonAsync($"/api/cards/{Guid.NewGuid()}/progress", new SaveProgress(p, 0))).StatusCode);
    }

    [Fact]
    public async Task Own_cards_can_be_added_and_edited()
    {
        CardText[] both = [Tea with { Meaning = "own-tea" }, Tea with { Language = "zh", Word = "茶", Pronunciation = "chá", Meaning = "own-tea" }];
        var added = (await (await http.PostAsJsonAsync("/api/cards", both)).Content.ReadFromJsonAsync<List<Card>>())!;
        Assert.Equal([("bn", "own-tea"), ("zh", "own-tea")], added.Select(c => (c.Language, c.Meaning)));
        var card = added[0];
        Assert.Equal(("চা", false), (card.Word, card.IsStarter));
        var edit = new EditCard(Tea with { English = "tea (drink)", Section = "Drinks" }, card.Version);
        (await http.PutAsJsonAsync($"/api/cards/{card.Id}", edit)).EnsureSuccessStatusCode();
        var saved = (await Cards()).Single(c => c.Id == card.Id);
        Assert.Equal(("tea (drink)", "own-tea"), (saved.English, saved.Meaning));
        Assert.All((await Cards()).Where(c => c.Meaning == "own-tea"), c => Assert.Equal("Drinks", c.Section));     // both languages move
    }

    [Fact]
    public async Task The_learner_can_add_right_answers()
    {
        var card = (await Cards()).Single(c => c.Word == "狗");
        async Task<HttpStatusCode> Accept(string text, bool english, int version) => (await http.PutAsJsonAsync($"/api/cards/{card.Id}/accepted", new AcceptAnswer(text, english, version))).StatusCode;
        Assert.Equal(HttpStatusCode.OK, await Accept("hound", true, 0));
        Assert.Equal(HttpStatusCode.OK, await Accept("小狗", false, 1));
        Assert.Equal(HttpStatusCode.OK, await Accept("小狗", false, 2));
        Assert.Equal(HttpStatusCode.Conflict, await Accept("犬", false, 0));
        Assert.Equal(HttpStatusCode.BadRequest, await Accept("two\nlines", false, 3));
        var saved = (await Cards()).Single(c => c.Id == card.Id);
        Assert.Equal(("hound", "小狗"), (saved.AcceptedEnglish, saved.Accepted));
    }

    [Fact]
    public async Task Bad_input_is_refused()
    {
        async Task Refused(CardText t) => Assert.Equal(HttpStatusCode.BadRequest, (await http.PostAsJsonAsync("/api/cards", new[] { Tea, t })).StatusCode);
        await Refused(Tea with { Language = "fr" });
        await Refused(Tea with { Word = " " });
        await Refused(Tea with { English = new string('x', 201) });
        await Refused(Tea with { Topic = null! });
        Assert.Equal(839, (await Cards()).Count);     // the good card beside each bad one was not added either
        Assert.Equal(HttpStatusCode.BadRequest, (await http.PostAsJsonAsync("/api/cards", Array.Empty<CardText>())).StatusCode);
        var card = (await Cards())[0];
        var bad = new SaveProgress(Progress.None with { State = CardState.Review }, 0);
        Assert.Equal(HttpStatusCode.BadRequest, (await http.PutAsJsonAsync($"/api/cards/{card.Id}/progress", bad)).StatusCode);
    }

    [Fact]
    public async Task Without_a_key_sentences_are_samples_that_use_the_words()
    {
        var cards = await Cards();
        var words = cards.Where(c => c.Kind == CardKind.Word && c.Section == "Everyday basics").Select(c => c.Id).ToArray();
        async Task<SentenceReply> Ask(string[] avoid) => (await (await http.PostAsJsonAsync("/api/sentences", new SentenceRequest(["bn", "hi", "zh"], words, avoid))).EnsureSuccessStatusCode().Content.ReadFromJsonAsync<SentenceReply>())!;

        var reply = await Ask([]);
        Assert.True(reply.IsSample);
        Assert.InRange(reply.Sentences.Length, 4, MadeSentence.PerRequest);
        Assert.All(reply.Sentences, s => Assert.Equal(["bn", "hi", "zh"], s.In.Select(v => v.Language)));
        Assert.Contains(reply.Sentences[0].In, v => cards.Any(c => words.Contains(c.Id) && c.Language == v.Language && MadeSentence.Uses(v.Text, c)));
        Assert.Contains(reply.Sentences, s => s.In.Any(v => v.Words.Length > 0));

        var seen = reply.Sentences.Select(s => s.English).ToArray();
        Assert.Empty((await Ask(seen)).Sentences.Select(s => s.English).Intersect(seen));
    }

    [Fact]
    public async Task Bad_requests_for_sentences_are_refused()
    {
        var word = (await Cards()).First(c => c.Kind == CardKind.Word).Id;
        foreach (var ask in new SentenceRequest[] { new([], [word], []), new(["fr"], [word], []), new(["bn"], [], []), new(["bn"], [Guid.NewGuid()], []), new(["bn"], [word], null!), new(["bn"], [word], [new string('a', 500)]) })
            Assert.Equal(HttpStatusCode.BadRequest, (await http.PostAsJsonAsync("/api/sentences", ask)).StatusCode);
    }

    [Fact]
    public async Task A_kept_sentence_keeps_its_other_answers()
    {
        var text = new CardText("zh", MadeSentence.Module, "我喝茶。", "wǒ hē chá", "I drink tea", Kind: CardKind.Sentence, Meaning: "abc", Note: "A tip", Accepted: "我在喝茶。", AcceptedEnglish: "I am drinking tea");
        (await http.PostAsJsonAsync("/api/cards", new[] { text })).EnsureSuccessStatusCode();
        var card = (await Cards()).Single(c => c.Topic == MadeSentence.Module);
        Assert.Equal(("A tip", "我在喝茶。", "I am drinking tea"), (card.Note, card.Accepted, card.AcceptedEnglish));
    }
}
