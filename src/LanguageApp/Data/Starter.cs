using System.Text.Json;
using System.Text.Json.Serialization;
using LanguageApp.Core;
using Microsoft.EntityFrameworkCore;

namespace LanguageApp.Data;

public static class Starter
{
    /// <summary>Raise this when starter-cards.json gains cards or moves them, and give new cards "since" with the new number.</summary>
    const int Edition = 7;

    /// <summary>One meaning, with its cards in every language.</summary>
    record StarterMeaning(string Id, string Module, CardKind Kind, string English, StarterCard[] Cards, string Note = "", string[]? Also = null, bool Apart = false, string Section = "");

    /// <param name="English">Only when it differs from the meaning's, as "older brother" does from "brother".</param>
    /// <param name="Was">The English of earlier editions, if it was changed.</param>
    /// <param name="Note">In place of the meaning's note, which is about Bangla and Mandarin.</param>
    record StarterCard(string Language, string Word, string Pronunciation, string? English = null, string? Was = null, int Since = 1, string[]? Also = null, string? Note = null);

    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    /// <summary>
    /// Brings the database and its starter cards up to date. Progress is kept, only cards newer than the database are added,
    /// and starter cards the learner has deleted or reworded are left alone.
    /// </summary>
    public static async Task PrepareAsync(AppDb db, TimeProvider time)
    {
        await db.Database.MigrateAsync();
        var settings = await db.Settings.SingleOrDefaultAsync();
        if (settings is null) db.Settings.Add(settings = new());
        if (settings.ContentVersion >= Edition) return;

        await using var file = typeof(Starter).Assembly.GetManifestResourceStream("starter-cards.json")!;
        var meanings = (await JsonSerializer.DeserializeAsync<StarterMeaning[]>(file, Json))!;
        var present = (await db.Cards.Where(c => c.IsStarter).ToListAsync()).ToLookup(c => (c.Language, c.Word));
        var added = time.GetUtcNow().UtcDateTime;
        foreach (var (position, (m, s)) in meanings.SelectMany(m => m.Cards.Select(c => (m, c))).Index())
        {
            var known = present[(s.Language, s.Word)].FirstOrDefault();
            if (known is not null)
            {
                (known.Topic, known.Section, known.Kind, known.Position, known.Meaning, known.Note) = (m.Module, m.Section, m.Kind, position, m.Id, s.Note ?? m.Note);
                if (known.English == s.Was) known.English = s.English ?? m.English;     // otherwise the learner reworded it
                (known.Accepted, known.AcceptedEnglish, known.Apart) = (Join(known.Accepted, s.Also), Join(known.AcceptedEnglish, m.Also), m.Apart);
                known.Version++;
            }
            else if (s.Since > settings.ContentVersion)
                db.Cards.Add(new()
                {
                    Id = Guid.CreateVersion7(),
                    Language = s.Language, Topic = m.Module, Section = m.Section, Kind = m.Kind, Meaning = m.Id, Note = s.Note ?? m.Note,
                    Accepted = Join("", s.Also), AcceptedEnglish = Join("", m.Also), Apart = m.Apart,
                    Word = s.Word, Pronunciation = s.Pronunciation, English = s.English ?? m.English,
                    IsStarter = true, Position = position, AddedUtc = added
                });
        }
        settings.ContentVersion = Edition;
        await db.SaveChangesAsync();
    }

    /// <summary>Adds answers to those a card has, which may include the learner's own.</summary>
    static string Join(string present, string[]? more) => string.Join('\n', Marking.Lines(present).Union(more ?? []));
}
