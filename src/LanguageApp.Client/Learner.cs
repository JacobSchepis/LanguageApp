using System.Net;
using System.Net.Http.Json;
using LanguageApp.Core;
using Microsoft.JSInterop;

namespace LanguageApp.Client;

public enum StudyMode { Recognise, Recall, Listen, Type }

/// <summary>
/// Everything the pages share: the cards, the settings and the current language.
/// Answers are applied here at once and saved in the background, so studying never waits for the network.
/// </summary>
public sealed class Learner(HttpClient http, IJSRuntime js, TimeProvider time) : IDisposable
{
    record Prefs(string? Language, StudyMode Mode);

    readonly HashSet<Guid> unsaved = [];
    readonly Dictionary<(string, DateOnly), int> extra = [];
    IJSInProcessObjectReference? browser;
    DotNetObjectReference<Learner>? self;
    bool saving, refreshing;
    int changes, notes;

    public event Action? Changed;

    public bool Ready { get; private set; }
    public string Language { get; private set; } = "bn";
    public StudyMode Mode { get; private set; }
    public string Note { get; private set; } = "";
    public List<Card> Cards { get; private set; } = [];
    public LearnerSettings Settings { get; private set; } = new();

    public string LanguageName => Language == "bn" ? "Bangla" : "Mandarin";
    /// <summary>For the HTML lang attribute, which picks the right font and glyphs.</summary>
    public string Tag => Language == "bn" ? "bn" : "zh-CN";
    public bool CanSay => browser?.Invoke<bool>("canSay", Language) ?? false;
    public DateTime NowUtc => time.GetUtcNow().UtcDateTime;
    public DateOnly Today => DateOnly.FromDateTime(time.GetLocalNow().DateTime);
    public IEnumerable<Card> InLanguage => StudyQueue.InOrder(Cards.Where(c => c.Language == Language));
    public IEnumerable<string> Topics => InLanguage.Select(c => c.Topic).Where(t => t != "").Distinct();

    public async Task StartAsync()
    {
        if (browser is null)
        {
            browser = await js.InvokeAsync<IJSInProcessObjectReference>("import", "./learner.js");
            self = DotNetObjectReference.Create(this);
            browser.InvokeVoid("start", self);
            var prefs = browser.Invoke<Prefs>("load");
            if (prefs.Language is "bn" or "zh") Language = prefs.Language;
            if (Enum.IsDefined(prefs.Mode)) Mode = prefs.Mode;
            browser.InvokeVoid("setLanguage", Language);
        }
        try
        {
            Settings = (await http.GetFromJsonAsync<LearnerSettings>("api/settings"))!;
            await LoadCardsAsync();
            Ready = true;
            Say("");
        }
        catch (Exception e) when (Offline(e)) { Say("Could not load your cards. Check your connection, then reload."); }
    }

    public void SetLanguage(string language)
    {
        Language = language;
        browser?.InvokeVoid("setLanguage", language);
        Remember();
        Changed?.Invoke();
    }

    public void SetMode(StudyMode mode) { Mode = mode; Remember(); }
    void Remember() => browser?.InvokeVoid("save", new Prefs(Language, Mode));

    public void Speak(string text) => browser?.InvokeVoid("speak", text, Language);

    /// <summary>Shows a message at the top of the page, for good or for a few seconds.</summary>
    public async void Say(string message, int seconds = 0)
    {
        var mine = ++notes;
        Note = message;
        Changed?.Invoke();
        if (seconds == 0) return;
        await Task.Delay(seconds * 1000);
        if (mine == notes) { Note = ""; Changed?.Invoke(); }
    }

    // Studying

    public Card? Find(Guid id) => Cards.Find(c => c.Id == id);

    public StudyQueue Queue(string topic) =>
        StudyQueue.Build(Cards, Language, topic, Settings.NewCardsPerDay + extra.GetValueOrDefault((Language, Today)), NowUtc, Today);

    public void LearnMoreToday(int cards) => extra[(Language, Today)] = extra.GetValueOrDefault((Language, Today)) + cards;

    public void SetProgress(Card card, Progress progress)
    {
        card.Progress = progress;
        changes++;
        unsaved.Add(card.Id);
        _ = SaveAsync();
    }

    async Task SaveAsync()
    {
        if (saving) return;
        saving = true;
        var failing = false;
        while (unsaved.Count > 0)
        {
            var id = unsaved.First();
            if (Find(id) is not { } card) { unsaved.Remove(id); continue; }
            var sent = card.Progress;
            HttpResponseMessage? reply = null;
            try { reply = await http.PutAsJsonAsync($"api/cards/{id}/progress", new SaveProgress(sent, card.Version)); }
            catch (Exception e) when (Offline(e)) { }

            if (reply is null || (int)reply.StatusCode >= 500)
            {
                if (!failing) Say("Your last answers are not saved yet. Keep this page open while it tries again.");
                failing = true;
                await Task.Delay(5000);
                continue;
            }
            changes++;
            if (reply.IsSuccessStatusCode)
            {
                card.Version++;
                if (card.Progress == sent) unsaved.Remove(id);
                if (failing) Say("Saved.", 3);
                failing = false;
            }
            else
            {
                unsaved.Remove(id);
                Say("That card was changed on another device, so the saved version is shown.", 6);
                await RefreshAsync();
            }
        }
        saving = false;
    }

    // Cards and settings. Each returns what went wrong, or null.

    public Task<string?> AddAsync(CardText text) => TryAsync(() => http.PostAsJsonAsync("api/cards", text));
    public Task<string?> EditAsync(Card card, CardText text) => TryAsync(() => http.PutAsJsonAsync($"api/cards/{card.Id}", new EditCard(text, card.Version)));
    public Task<string?> DeleteAsync(Card card) => TryAsync(() => http.DeleteAsync($"api/cards/{card.Id}"));

    public async Task<string?> SaveSettingsAsync(LearnerSettings settings)
    {
        var problem = await TryAsync(() => http.PutAsJsonAsync("api/settings", settings));
        if (problem is null) { Settings = settings; Changed?.Invoke(); }
        return problem;
    }

    async Task<string?> TryAsync(Func<Task<HttpResponseMessage>> send)
    {
        try
        {
            var reply = await send();
            changes++;
            if (reply.IsSuccessStatusCode || reply.StatusCode is HttpStatusCode.Conflict or HttpStatusCode.NotFound) await RefreshAsync();
            return reply.IsSuccessStatusCode ? null
                : reply.StatusCode is HttpStatusCode.Conflict or HttpStatusCode.NotFound ? "This card was just changed somewhere else. Close this and try again."
                : reply.StatusCode is HttpStatusCode.BadRequest ? await reply.Content.ReadFromJsonAsync<string>()
                : "The server could not save that. Try again.";
        }
        catch (Exception e) when (Offline(e)) { return "Could not reach the server. Check your connection and try again."; }
    }

    // Keeping up with other devices

    [JSInvokable] public Task CameBack() => Ready ? RefreshAsync() : StartAsync();
    [JSInvokable] public void VoicesChanged() => Changed?.Invoke();

    async Task RefreshAsync()
    {
        if (refreshing) return;
        refreshing = true;
        try { await LoadCardsAsync(); }
        catch (Exception e) when (Offline(e)) { }     // the copy on screen is still good
        finally { refreshing = false; }
        Changed?.Invoke();
    }

    async Task LoadCardsAsync()
    {
        List<Card> latest;
        int before;
        do
        {
            before = changes;
            latest = (await http.GetFromJsonAsync<List<Card>>("api/cards"))!;
        } while (before != changes);     // something was saved meanwhile, so this copy may be old
        foreach (var card in latest)
            if (unsaved.Contains(card.Id) && Find(card.Id) is { } mine) (card.Progress, card.Version) = (mine.Progress, mine.Version);
        Cards = latest;
    }

    static bool Offline(Exception e) => e is HttpRequestException or TaskCanceledException;

    public void Dispose() { browser?.Dispose(); self?.Dispose(); }
}
