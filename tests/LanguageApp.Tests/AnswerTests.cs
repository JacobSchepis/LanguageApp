using LanguageApp.Core;

namespace LanguageApp.Tests;

public class AnswerTests
{
    static Mark Check(string typed, string word, string pronunciation, string language) =>
        new Marking(language, [.. Marking.WaysToWrite(new Card { Word = word, Pronunciation = pronunciation })]).Check(typed);

    [Theory]
    [InlineData("你最近怎么样？")]
    [InlineData(" 你最近 怎么样")]
    [InlineData("nǐ zuìjìn zěnmeyàng?")]
    [InlineData("NI zuijin zen me yang")]
    public void Spaces_punctuation_case_and_tones_do_not_matter(string typed) => Assert.Equal(Mark.Right, Check(typed, "你最近怎么样？", "nǐ zuìjìn zěnmeyàng?", "zh"));

    [Theory]
    [InlineData("হ্যাঁ", Mark.Right)]
    [InlineData("hya", Mark.Right)]
    [InlineData("না", Mark.Wrong)]
    public void Bangla_matches_too(string typed, Mark mark) => Assert.Equal(mark, Check(typed, "হ্যাঁ", "hyã", "bn"));

    [Fact]
    public void Punctuation_alone_never_matches_a_card_without_pronunciation() => Assert.Equal(Mark.Wrong, Check("?", "না", "", "bn"));

    [Theory]
    [InlineData("")]
    [InlineData(" BOY ")]
    [InlineData("लड़")]
    [InlineData("laṛkā")]
    [InlineData("larka")]
    [InlineData("ladka")]     // the word picker used to miss this one
    public void A_search_finds_a_word_however_it_is_spelled(string search) =>
        Assert.True(Answers.Finds(search, new Card { Language = "hi", Word = "लड़का", Pronunciation = "laṛkā", English = "boy" }));

    [Theory]
    [InlineData("girl")]
    [InlineData("ladki")]
    [InlineData("?")]
    public void A_search_leaves_other_words_out(string search) =>
        Assert.False(Answers.Finds(search, new Card { Language = "hi", Word = "लड़का", Pronunciation = "laṛkā", English = "boy" }));
}
