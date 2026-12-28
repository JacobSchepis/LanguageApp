using System.Text.Json;
using LanguageApp.Core;
using Microsoft.EntityFrameworkCore;

namespace LanguageApp.Data;

public static class Starter
{
    record StarterCard(string Language, string Topic, string Word, string Pronunciation, string English);

    /// <summary>
    /// Brings the database up to date and fills it the first time only. The settings row marks that as done,
    /// so starter cards the learner edits or deletes stay that way.
    /// </summary>
    public static async Task PrepareAsync(AppDb db, TimeProvider time)
    {
        await db.Database.MigrateAsync();
        if (await db.Settings.AnyAsync()) return;

        await using var file = typeof(Starter).Assembly.GetManifestResourceStream("starter-cards.json")!;
        var cards = (await JsonSerializer.DeserializeAsync<StarterCard[]>(file, JsonSerializerOptions.Web))!;
        var added = time.GetUtcNow().UtcDateTime;
        db.Cards.AddRange(cards.Select((c, i) => new Card
        {
            Id = Guid.CreateVersion7(),
            Language = c.Language, Topic = c.Topic, Word = c.Word, Pronunciation = c.Pronunciation, English = c.English,
            IsStarter = true, Position = i, AddedUtc = added
        }));
        db.Settings.Add(new LearnerSettings());
        await db.SaveChangesAsync();
    }
}
