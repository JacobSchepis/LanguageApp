using LanguageApp.Core;

namespace LanguageApp.Tests;

public class LetterTests
{
    static Card Word(string word, string english, string language = "bn") => new() { Word = word, English = english, Language = language, IsStarter = true };

    [Fact]
    public void Each_script_is_complete_and_has_no_doubles()
    {
        foreach (var language in Card.Languages)
        {
            var all = Letters.All(language);
            Assert.All(all, l => Assert.True(l.Text != "" && l.Sound != ""));
            // ক and क are shown twice on purpose, to compare them with their vowel signs.
            Assert.Equal(language == "zh" ? 214 : all.Count - 1, all.Select(l => l.Text).Distinct().Count());
        }
        Assert.Superset("অআইঈউঊঋএঐওঔকখগঘঙচছজঝঞটঠডঢণতথদধনপফবভমযরলশষসহ".Select(c => c.ToString()).ToHashSet(), Letters.All("bn").Select(l => l.Text).ToHashSet());
        Assert.Superset("अआइईउऊऋएऐओऔकखगघङचछजझञटठडढणतथदधनपफबभमयरलवशषसह".Select(c => c.ToString()).ToHashSet(), Letters.All("hi").Select(l => l.Text).ToHashSet());
        Assert.Equal(214, Letters.All("zh").Select(l => l.Meaning).Distinct().Count());
    }

    [Fact]
    public void Radicals_follow_the_official_list()
    {
        // Unicode has the 214 in order, each equal to its ordinary character.
        foreach (var (i, l) in Letters.All("zh").Index())
            Assert.Contains(((char)(0x2F00 + i)).ToString().Normalize(System.Text.NormalizationForm.FormKC), (l.Forms ?? []).Append(l.Text));
        Assert.Equal(40, Letters.In("zh").Where(g => g.Part == Letters.Common).Sum(g => g.Letters.Count));
    }

    [Fact]
    public void Examples_show_the_letter_itself()
    {
        Card[] cards = [Word("পড়া", "to read"), Word("ডিম", "egg"), Word("ক্ষমা", "sorry"), Word("এক", "one"), Word("বই", "book")];
        string? For(string text) => Letters.Example(Letters.All("bn").First(l => l.Text.Normalize() == text.Normalize()), "bn", cards)?.Word;
        Assert.Equal("ডিম", For("ড"));
        Assert.Equal("পড়া", For("ড়"));
        Assert.Equal("ক্ষমা", For("ক্ষ"));
        Assert.Equal("ডিম", For("কি"));     // the sign, on another letter
        Assert.Equal("এক", For("১"));
        Assert.Null(For("ঝ"));
    }

    [Fact]
    public void Practice_always_has_one_right_answer()
    {
        foreach (var language in Card.Languages)
            foreach (var letters in Letters.In(language).Select(g => g.Letters).Append(Letters.All(language)))
                for (var seed = 0; seed < 10; seed++)
                {
                    var plan = Letters.Practise(letters, language, [], new Random(seed));
                    var asked = Math.Min(8, letters.Count);
                    Assert.Equal(asked * 2, plan.Count(e => e.Kind == ExerciseKind.Choose));
                    foreach (var e in plan)
                    {
                        if (e.Kind == ExerciseKind.Match)
                        {
                            Assert.InRange(e.Pairs.Count, 3, 5);
                            var sounds = e.Pairs.SelectMany(p => p.Right.Text.Split(", ")).ToList();
                            Assert.Equal(sounds.Count, sounds.Distinct().Count());
                            continue;
                        }
                        Assert.Equal(4, e.Options.Select(o => o.Text).Distinct().Count());
                        Assert.Single(e.Options, o => e.Marking.Check(o.Text) == Mark.Right);
                        if (e.Direction.To == Direction.English)
                        {
                            Assert.Single(e.Options, o => o.Text.Split(", ").Intersect(e.Answer.Text.Split(", ")).Any());
                            Assert.DoesNotContain($"written {e.Prompt.Text}", e.Tests.Note);
                            if (e.Prompt.Text == "月") Assert.DoesNotContain(e.Options, o => o.Text == "meat, body");
                        }
                        Assert.NotEqual("阝", e.Prompt.Text);     // it is two radicals
                    }
                }
    }
}
