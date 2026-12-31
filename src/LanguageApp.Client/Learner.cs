using System.Net;
using System.Net.Http.Json;
using LanguageApp.Core;
using Microsoft.JSInterop;

namespace LanguageApp.Client;

/// <summary>
/// Everything the pages share: the cards, the preferences and the current languages.
/// Answers are applied here at once and saved in the background, so a lesson never waits for the network.
/// </summary>
public sealed class Learner(HttpClient http, IJSRuntime js, TimeProvider time) : IDisposable
{
    record Prefs(string? Language, string[]? SkippedDirections = null, bool HideSounds = false, DateTime? ListenAgainUtc = null);

    readonly HashSet<Guid> unsaved = [];
    HashSet<string> skipped = [];
    IJSInProcessObjectReference? browser;
    DotNetObjectReference<Learner>? self;
    bool saving, refreshing;
    int changes, notes;

    public event Action? Changed;

    public bool Ready { get; private set; }
    /// <summary>The languages being learned right now, at least one, in a steady order.</summary>
    public string[] Chosen { get; private set; } = ["bn"];
    /// <summary>The same as one text, such as "bn,zh", to notice when it changes.</summary>
    public string Choice => string.Join(',', Chosen);
    public string Note { get; private set; } = "";
    public List<Card> Cards { get; private set; } = [];

    public bool Mixed => Chosen.Length > 1;
    public string ChoiceName => Languages.Names(Chosen);
    public bool CanSay(string language) => browser?.Invoke<bool>("canSay", language) ?? false;
    public DateTime NowUtc => time.GetUtcNow().UtcDateTime;
    public DateOnly Today => DateOnly.FromDateTime(time.GetLocalNow().DateTime);
    public IEnumerable<Card> InChoice => Cards.Where(c => Chosen.Contains(c.Language));
    public LearningPath Path => LearningPath.Build(Cards, Chosen);
    public IEnumerable<string> Topics => Path.Modules.Select(m => m.Name);

    public async Task StartAsync()
    {
        if (browser is null)
        {
            browser = await js.InvokeAsync<IJSInProcessObjectReference>("import", "./learner.js");
            self = DotNetObjectReference.Create(this);
            browser.InvokeVoid("start", self);
            var prefs = browser.Invoke<Prefs>("load");
            var saved = prefs.Language == "both" ? ["bn", "zh"] : (prefs.Language ?? "").Split(',');     // "both" is from before there was Hindi
            if (Languages.All.Intersect(saved).ToArray() is { Length: > 0 } chosen) Chosen = chosen;
            skipped = [.. prefs.SkippedDirections ?? []];
            HideSounds = prefs.HideSounds;
            listenAgainUtc = prefs.ListenAgainUtc;
            EndPauseIfOver();
            ShowColours();
        }
        try
        {
            await LoadCardsAsync();
            Ready = true;
            Say("");
        }
        catch (Exception e) when (Offline(e)) { Say("Could not load your cards. Check your connection, then reload."); }
    }

    /// <summary>Each language has its own colours, and a mix has another.</summary>
    void ShowColours() => browser?.InvokeVoid("setLanguage", Mixed ? "mixed" : Chosen[0]);

    /// <summary>Adds a language or leaves it out. The last one stays.</summary>
    public void Toggle(string language)
    {
        if (Choice == language) { Say("Pick another language first, then turn this one off.", 4); return; }
        Chosen = [.. Languages.All.Where(l => Chosen.Contains(l) != (l == language))];
        ShowColours();
        Remember();
        Changed?.Invoke();
    }

    void Remember() => browser?.InvokeVoid("save", new Prefs(Choice, [.. skipped], HideSounds, listenAgainUtc));

    public void ScrollToTop() => browser?.InvokeVoid("scrollToTop");

    public void Speak(Card card) => Speak(card.Word, card.Language);
    public void Speak(string text, string language) => browser?.InvokeVoid("speak", text, language);

    // Pausing the listening exercises, for when the learner cannot have sound on

    const int PauseMinutes = 15;
    DateTime? listenAgainUtc;

    public bool ListeningPaused => listenAgainUtc is not null;
    /// <summary>When listening comes back, in the learner's own time.</summary>
    public string ListenAgainAt => listenAgainUtc is { } t ? TimeZoneInfo.ConvertTimeFromUtc(t, time.LocalTimeZone).ToString("t") : "";

    public void PauseListening()
    {
        listenAgainUtc = NowUtc.AddMinutes(PauseMinutes);
        browser?.InvokeVoid("hush");
        Remember();
        Say($"No listening exercises until {ListenAgainAt}.", 5);
    }

    public void ResumeListening() { listenAgainUtc = null; Remember(); Changed?.Invoke(); }

    /// <summary>Checked when a lesson is planned, so that a pause running out never changes one under way.</summary>
    void EndPauseIfOver() { if (listenAgainUtc <= NowUtc) listenAgainUtc = null; }

    // Lessons

    /// <summary>Leave out pinyin and phonetics wherever the word itself is shown.</summary>
    public bool HideSounds { get; private set; }
    public void SetHideSounds(bool hide) { HideSounds = hide; Remember(); Changed?.Invoke(); }

    public bool Practises(Direction d) => !skipped.Contains(d.Key);
    public void SetPractises(Direction d, bool practise)
    {
        if (practise) skipped.Remove(d.Key); else skipped.Add(d.Key);
        Remember();
    }

    /// <summary>Words and sentences started earlier that should come back now.</summary>
    public int DueCount => InChoice.Count(c => Scheduler.IsDue(c.Progress, NowUtc, Today));

    public Lesson PlanLesson(LessonScope scope)
    {
        EndPauseIfOver();
        return LessonPlan.Build(Cards, scope, Chosen, Direction.Among(Chosen).Where(Practises), l => !ListeningPaused && CanSay(l), NowUtc, Today, Random.Shared);
    }

    // Sentences made from chosen words

    public async Task<(SentenceReply? Reply, string? Problem)> MakeSentencesAsync(IEnumerable<Entry> words, IEnumerable<string> avoid)
    {
        var ask = new SentenceRequest(Chosen, [.. words.SelectMany(w => w.Cards).Select(c => c.Id)], [.. avoid.TakeLast(MadeSentence.MostAvoided)]);
        try
        {
            var reply = await http.PostAsJsonAsync("api/sentences", ask);
            if (reply.IsSuccessStatusCode) return (await reply.Content.ReadFromJsonAsync<SentenceReply>(), null);
            return (null, reply.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.BadGateway && reply.Content.Headers.ContentType?.MediaType == "application/json"
                ? await reply.Content.ReadFromJsonAsync<string>() : "The server could not do that. Try again.");
        }
        catch (Exception e) when (Offline(e)) { return (null, "Could not reach the server. Check your connection and try again."); }
    }

    public Lesson PlanSentences(IReadOnlyCollection<Card> made)
    {
        EndPauseIfOver();
        return LessonPlan.FromSentences(made, Cards, Chosen, Direction.Among(Chosen).Where(Practises), l => !ListeningPaused && CanSay(l), Random.Shared);
    }

    /// <summary>Saves a made sentence as the learner's own cards. It has just been practised, so it starts on its schedule.</summary>
    public async Task<string?> KeepAsync(IReadOnlyList<Card> made, Func<Card, bool> right)
    {
        if (await AddAsync([.. made.Select(c => new CardText(c.Language, c.Topic, c.Word, c.Pronunciation, c.English, Kind: c.Kind, Meaning: c.Meaning, Note: c.Note, Accepted: c.Accepted, AcceptedEnglish: c.AcceptedEnglish))]) is { } problem) return problem;
        foreach (var c in made)
            if (Cards.Find(own => own.Meaning == c.Meaning && own.Language == c.Language) is { } own)
                SetProgress(own, Scheduler.AfterExercise(own.Progress, right(c), false, NowUtc, Today));
        return null;
    }

    /// <summary>Saves an answer the learner says is right too.</summary>
    public async Task<string?> AcceptAsync(Guid id, string text, bool isEnglish)
    {
        for (var i = 0; i < 100 && unsaved.Contains(id); i++) await Task.Delay(50);     // progress being saved would change the version
        return Find(id) is { } card ? await TryAsync(() => http.PutAsJsonAsync($"api/cards/{id}/accepted", new AcceptAnswer(text, isEnglish, card.Version))) : null;
    }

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

    /// <summary>How well a word is known, in the learner's terms.</summary>
    public static string Status(Card c) => c.Progress switch
    {
        { State: CardState.New } => "New",
        { State: CardState.Learning } => "Learning",
        { IntervalDays: >= 21 } => "Known",
        _ => "Reviewing"
    };

    // Progress

    public Card? Find(Guid id) => Cards.Find(c => c.Id == id);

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

    // Cards. Each returns what went wrong, or null.

    public Task<string?> AddAsync(List<CardText> texts) => TryAsync(() => http.PostAsJsonAsync("api/cards", texts));
    public Task<string?> EditAsync(Card card, CardText text) => TryAsync(() => http.PutAsJsonAsync($"api/cards/{card.Id}", new EditCard(text, card.Version)));
    public Task<string?> DeleteAsync(Card card) => TryAsync(() => http.DeleteAsync($"api/cards/{card.Id}"));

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
