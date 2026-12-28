using LanguageApp.Core;

namespace LanguageApp.Tests;

public class AnswerTests
{
    static readonly Card Mandarin = new() { Word = "你最近怎么样？", Pronunciation = "nǐ zuìjìn zěnmeyàng?" };
    static readonly Card Bangla = new() { Word = "হ্যাঁ", Pronunciation = "hyã" };

    [Theory]
    [InlineData("你最近怎么样？")]
    [InlineData(" 你最近 怎么样")]
    public void Script_matches_without_spaces_or_punctuation(string typed) => Assert.Equal(AnswerMatch.Script, Answers.Check(typed, Mandarin));

    [Theory]
    [InlineData("nǐ zuìjìn zěnmeyàng?")]
    [InlineData("NI zuijin zen me yang")]
    public void Romanisation_matches_without_case_or_tones(string typed) => Assert.Equal(AnswerMatch.Sound, Answers.Check(typed, Mandarin));

    [Fact]
    public void Bangla_matches_too()
    {
        Assert.Equal(AnswerMatch.Script, Answers.Check("হ্যাঁ", Bangla));
        Assert.Equal(AnswerMatch.Sound, Answers.Check("hya", Bangla));
        Assert.Equal(AnswerMatch.None, Answers.Check("না", Bangla));
    }

    [Fact]
    public void A_card_without_pronunciation_never_matches_by_sound() =>
        Assert.Equal(AnswerMatch.None, Answers.Check("?", new Card { Word = "না", Pronunciation = "" }));
}
