using LanguageApp.Core;
using LanguageApp.Data;
using Microsoft.EntityFrameworkCore;

namespace LanguageApp.Sentences;

/// <summary>
/// Stands in while there is no AI: picks sentences from the modules that use the chosen words, or failing that come from the same modules.
/// Real sentences, so that nothing wrong is learned from a sample. Costs nothing.
/// </summary>
public sealed class SampleWriter(AppDb db) : ISentenceWriter
{
    public bool IsSample => true;

    public async Task<IReadOnlyList<MadeSentence>> WriteAsync(SentenceBrief brief, CancellationToken cancel)
    {
        var cards = await db.Cards.AsNoTracking().Where(c => c.Topic != MadeSentence.Module && brief.Languages.Contains(c.Language)).ToListAsync(cancel);
        var glossary = cards.Where(c => c.Kind == CardKind.Word).OrderByDescending(c => c.Word.Length).ToList();
        var topics = brief.Words.Select(w => w.Topic).ToHashSet();

        return [.. cards.Where(c => c.Kind == CardKind.Sentence && c.Meaning != "" && !c.Apart && !brief.Avoid.Contains(c.English))
            .GroupBy(c => c.Meaning)
            .Where(g => brief.Languages.All(l => g.Any(c => c.Language == l)) && g.Select(c => c.English).Distinct().Count() == 1)
            .Select(g => (Cards: g.OrderBy(c => c.Position).ToList(), Used: brief.Words.Where(w => g.Any(c => c.Language == w.Language && MadeSentence.Uses(c.Word, w))).Select(w => w.Meaning).Distinct().Count()))
            .Where(s => s.Used > 0 || topics.Contains(s.Cards[0].Topic))
            .OrderByDescending(s => s.Used).ThenBy(_ => Random.Shared.Next())
            .Take(MadeSentence.PerRequest).Select(s => Make(s.Cards, brief.Languages, glossary))];
    }

    static MadeSentence Make(List<Card> cards, string[] languages, List<Card> glossary) =>
        new(cards[0].English, Marking.Lines(cards[0].AcceptedEnglish), [.. languages.Select(l =>
        {
            var same = cards.Where(c => c.Language == l).ToList();
            return new MadeVersion(l, same[0].Word, same[0].Pronunciation, [.. same.Skip(1).Select(c => c.Word).Concat(Marking.Lines(same[0].Accepted))], Words(same[0], glossary));
        })], Entry.Notes(cards));

    /// <summary>The words of a sentence that have cards, longest first so that 地铁站 is not taken for 地铁, then in reading order.</summary>
    static MadeWord[] Words(Card sentence, List<Card> glossary)
    {
        List<Card> found = [];
        foreach (var word in glossary.Where(w => w.Language == sentence.Language && MadeSentence.Uses(sentence.Word, w)))
            if (!found.Any(f => f.Word.Contains(word.Word))) found.Add(word);
        return [.. found.OrderBy(w => sentence.Word.IndexOf(w.Word, StringComparison.Ordinal)).Select(w => new MadeWord(w.Word, w.Pronunciation, w.English))];
    }
}
