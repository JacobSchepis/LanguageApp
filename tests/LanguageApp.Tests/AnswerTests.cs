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
}
