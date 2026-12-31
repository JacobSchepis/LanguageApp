using Microsoft.AspNetCore.Http.HttpResults;
using LanguageApp.Core;
using LanguageApp.Data;
using LanguageApp.Sentences;
using Microsoft.EntityFrameworkCore;

namespace LanguageApp;

public static class Api
{
    public static void MapApi(this WebApplication app)
    {
        var api = app.MapGroup("/api");

        api.MapGet("/cards", (AppDb db) => db.Cards.AsNoTracking().ToListAsync());

        // Several at once, because one meaning can come in more than one language.
        api.MapPost("/cards", async (CardText[] texts, AppDb db, TimeProvider time) =>
        {
            if (texts.Length is 0 or > 10) return Results.BadRequest("Add between 1 and 10 cards at a time.");
            if (texts.Select(Problem).FirstOrDefault(p => p is not null) is { } problem) return Results.BadRequest(problem);
            var cards = texts.Select((text, i) =>
            {
                var card = new Card { Id = Guid.CreateVersion7(), AddedUtc = time.GetUtcNow().UtcDateTime, Position = i, Meaning = text.Meaning, Note = text.Note.Trim(), Accepted = text.Accepted, AcceptedEnglish = text.AcceptedEnglish };
                Apply(card, text);
                return card;
            }).ToList();
            db.Cards.AddRange(cards);
            await db.SaveChangesAsync();
            return Results.Ok(cards);
        });

        api.MapPut("/cards/{id:guid}", async (Guid id, EditCard edit, AppDb db) =>
        {
            if (Problem(edit.Text) is { } problem) return Results.BadRequest(problem);
            var result = await Change(db, id, edit.Version, c => Apply(c, edit.Text));
            // A meaning's cards are shown together, so they change group together.
            if (result is Ok<Card> { Value: { Meaning: not "" } card })
                await db.Cards.Where(c => c.Meaning == card.Meaning && c.Topic == card.Topic && c.Id != id).ExecuteUpdateAsync(u => u.SetProperty(c => c.Section, card.Section));
            return result;
        });

        api.MapPut("/cards/{id:guid}/progress", async (Guid id, SaveProgress save, AppDb db) =>
            Valid(save.Progress) ? await Change(db, id, save.Version, c => c.Progress = save.Progress) : Results.BadRequest("That progress is not valid."));

        api.MapPut("/cards/{id:guid}/accepted", async (Guid id, AcceptAnswer answer, AppDb db) =>
        {
            var text = answer.Text?.Trim() ?? "";
            if (text == "" || text.Length > Card.MaxText || text.Contains('\n')) return Results.BadRequest("That answer cannot be saved.");
            return await Change(db, id, answer.Version, c =>
            {
                var all = string.Join('\n', Marking.Lines(answer.IsEnglish ? c.AcceptedEnglish : c.Accepted).Union([text]));
                if (all.Length > Card.MaxAccepted) return;
                if (answer.IsEnglish) c.AcceptedEnglish = all; else c.Accepted = all;
            });
        });

        api.MapDelete("/cards/{id:guid}", async (Guid id, AppDb db) =>
        {
            await db.Cards.Where(c => c.Id == id).ExecuteDeleteAsync();
            return Results.NoContent();
        });

        // Can cost money, so it must stay behind the sign-in once the app is hosted.
        api.MapPost("/sentences", async (SentenceRequest ask, AppDb db, ISentenceWriter writer, ILoggerFactory logs, CancellationToken cancel) =>
        {
            if (Problem(ask) is { } problem) return Results.BadRequest(problem);
            var words = await db.Cards.AsNoTracking().Where(c => ask.Cards.Contains(c.Id) && c.Kind == CardKind.Word && ask.Languages.Contains(c.Language)).OrderBy(c => c.Position).ToListAsync(cancel);
            if (words.Count == 0) return Results.BadRequest("Those words are no longer there. Choose them again.");
            var known = (await db.Cards.AsNoTracking().Where(c => c.Kind == CardKind.Word && ask.Languages.Contains(c.Language) && c.Progress.State != CardState.New).ToListAsync(cancel))
                .ExceptBy(ask.Cards, c => c.Id).OrderBy(_ => Random.Shared.Next()).Take(80).ToList();
            try
            {
                var made = MadeSentence.Usable(await writer.WriteAsync(new(ask.Languages, words, known, ask.Avoid), cancel), ask.Languages, ask.Avoid);
                return Results.Ok(new SentenceReply(made, writer.IsSample));
            }
            catch (SentenceException e)
            {
                logs.CreateLogger("Sentences").LogWarning(e, "No sentences were written");
                return Results.Json(e.Message, statusCode: StatusCodes.Status502BadGateway);
            }
        });
    }

    /// <summary>Saves only if nothing else has changed the card since the caller last saw it.</summary>
    static async Task<IResult> Change(AppDb db, Guid id, int version, Action<Card> change)
    {
        var card = await db.Cards.FindAsync(id);
        if (card is null) return Results.NotFound();
        if (card.Version != version) return Results.Conflict();
        change(card);
        card.Version++;
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateConcurrencyException) { return Results.Conflict(); }
        return Results.Ok(card);
    }

    static void Apply(Card card, CardText t)
    {
        (card.Language, card.Topic, card.Word) = (t.Language, t.Topic.Trim(), t.Word.Trim());
        (card.Pronunciation, card.English) = (t.Pronunciation.Trim(), t.English.Trim());
        (card.Example, card.ExampleEnglish) = (t.Example.Trim(), t.ExampleEnglish.Trim());
        (card.Kind, card.Section) = (t.Kind, t.Section.Trim());
    }

    static string? Problem(CardText? t) =>
        t is null ? "A card is missing."
        : !Card.Languages.Contains(t.Language) ? $"The language must be one of {string.Join(", ", Card.Languages)}."
        : !Enum.IsDefined(t.Kind) ? "A card is a word or a sentence."
        : string.IsNullOrWhiteSpace(t.Word) || string.IsNullOrWhiteSpace(t.English) ? "A card needs a word and its English."
        : new[] { t.Topic, t.Section, t.Word, t.Pronunciation, t.English }.Any(s => s is null || s.Length > Card.MaxText)
            || t.Meaning is null || t.Meaning.Length > Card.MaxMeaning
            || new[] { t.Accepted, t.AcceptedEnglish }.Any(s => s is null || s.Length > Card.MaxAccepted)
            || new[] { t.Example, t.ExampleEnglish, t.Note }.Any(s => s is null || s.Length > Card.MaxExample) ? "Some text is missing or too long."
        : null;

    static string? Problem(SentenceRequest ask) =>
        ask.Languages is not { Length: > 0 } || ask.Languages.Except(Card.Languages).Any() || ask.Languages.Distinct().Count() != ask.Languages.Length ? "Choose at least one language."
        : ask.Cards is not { Length: > 0 } ? "Choose some words first."
        : ask.Cards.Length > MadeSentence.MostWords * 10 ? $"Choose up to {MadeSentence.MostWords} words."
        : ask.Avoid is null || ask.Avoid.Length > MadeSentence.MostAvoided || ask.Avoid.Any(a => a is null || a.Length > Card.MaxText) ? "Too many sentences to avoid."
        : null;

    static bool Valid(Progress? p) =>
        p is { IntervalDays: >= 0 and <= Scheduler.LongestInterval, Step: 0 or 1, Ease: >= Scheduler.LowestEase and < 1000, Lapses: >= 0, Repetitions: >= 0 }
        && p.State switch
        {
            CardState.New => p == Progress.None,
            CardState.Learning => p is { DueAtUtc: not null, DueOn: null, FirstStudied: not null },
            CardState.Review => p is { DueOn: not null, DueAtUtc: null, FirstStudied: not null },
            _ => false
        };
}
