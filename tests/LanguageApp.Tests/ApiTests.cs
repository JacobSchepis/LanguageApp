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
    WebApplicationFactory<Program> Start() => new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.UseSetting("ConnectionStrings:Database", $"Data Source={file}"));
    public void Dispose() { app.Dispose(); SqliteConnection.ClearAllPools(); File.Delete(file); }

    async Task<List<Card>> Cards(HttpClient? client = null) => (await (client ?? http).GetFromJsonAsync<List<Card>>("/api/cards"))!;
    static readonly CardText Tea = new("bn", "My cards", "চা", "cha", "tea");

    [Fact]
    public async Task Starter_cards_are_there_and_new()
    {
        var cards = await Cards();
        Assert.Equal((84, 82), (cards.Count(c => c.Language == "bn"), cards.Count(c => c.Language == "zh")));
        Assert.All(cards, c => Assert.Equal(Progress.None, c.Progress));
        Assert.Equal(10, (await http.GetFromJsonAsync<LearnerSettings>("/api/settings"))!.NewCardsPerDay);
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
        Assert.Equal(165, after.Count);
        var saved = after.Single(c => c.Id == cards[0].Id);
        Assert.Equal((learning, 1, DateTimeKind.Utc), (saved.Progress, saved.Version, saved.Progress.DueAtUtc!.Value.Kind));
        Assert.Equal(review, after.Single(c => c.Id == cards[1].Id).Progress);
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
        var card = (await (await http.PostAsJsonAsync("/api/cards", Tea)).Content.ReadFromJsonAsync<Card>())!;
        Assert.Equal(("চা", false), (card.Word, card.IsStarter));
        var edit = new EditCard(Tea with { English = "tea (drink)" }, card.Version);
        (await http.PutAsJsonAsync($"/api/cards/{card.Id}", edit)).EnsureSuccessStatusCode();
        Assert.Equal("tea (drink)", (await Cards()).Single(c => c.Id == card.Id).English);
    }

    [Fact]
    public async Task Bad_input_is_refused()
    {
        async Task Refused(CardText t) => Assert.Equal(HttpStatusCode.BadRequest, (await http.PostAsJsonAsync("/api/cards", t)).StatusCode);
        await Refused(Tea with { Language = "fr" });
        await Refused(Tea with { Word = " " });
        await Refused(Tea with { English = new string('x', 201) });
        await Refused(Tea with { Topic = null! });
        var card = (await Cards())[0];
        var bad = new SaveProgress(Progress.None with { State = CardState.Review }, 0);
        Assert.Equal(HttpStatusCode.BadRequest, (await http.PutAsJsonAsync($"/api/cards/{card.Id}/progress", bad)).StatusCode);
    }

    [Fact]
    public async Task New_cards_a_day_stays_within_limits()
    {
        await http.PutAsJsonAsync("/api/settings", new LearnerSettings { NewCardsPerDay = 500 });
        Assert.Equal(100, (await http.GetFromJsonAsync<LearnerSettings>("/api/settings"))!.NewCardsPerDay);
    }
}
