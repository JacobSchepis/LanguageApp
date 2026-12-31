using System.Net;
using System.Text;
using System.Text.Json;
using LanguageApp.Core;
using LanguageApp.Sentences;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace LanguageApp.Tests;

public class SentenceTests
{
    static readonly string[] Both = ["bn", "zh"];

    static MadeSentence Tea(string english = "I drink tea") => new(english, ["I am drinking tea"],
        [new("bn", "আমি চা খাই।", "ami cha khai", [], [new("আমি", "ami", "I"), new("চা", "cha", "tea"), new("খাই", "khai", "drink")]),
         new("zh", "我喝茶。", "wǒ hē chá", ["我在喝茶。"], [new("我", "wǒ", "I"), new("喝", "hē", "drink"), new("茶", "chá", "tea")])]);

    static MadeSentence[] Usable(params MadeSentence?[] made) => MadeSentence.Usable(made, Both, ["Seen already."]);

    [Fact]
    public void A_good_sentence_is_kept_and_repeats_are_not()
    {
        var made = Assert.Single(Usable(Tea(), Tea("I drink tea."), Tea("Seen already")));
        Assert.Equal(Both, made.In.Select(v => v.Language));
        Assert.Equal(3, made.In[0].Words.Length);
    }

    [Fact]
    public void Sentences_that_could_not_be_practised_are_left_out()
    {
        var tea = Tea();
        Assert.Empty(Usable(null, tea with { English = " " }, tea with { English = new string('a', 201) }, tea with { In = null! }, tea with { In = [tea.In[0]] },
            tea with { In = [tea.In[0], tea.In[1] with { Text = "wǒ hē chá" }] }, tea with { In = [tea.In[0], tea.In[1] with { Text = "我喝tea" }] },
            tea with { In = [tea.In[0], tea.In[1] with { Sound = "" }] }, tea with { In = [tea.In[1] with { Language = "bn" }, tea.In[1]] }));
        // Smaller faults are only tidied away.
        var tidied = Assert.Single(Usable(tea with { AlsoEnglish = null!, In = [tea.In[0] with { Words = null! }, tea.In[1] with { Also = ["我喝茶。", " ", "我\n在喝茶"], Words = [new("咖啡", "kāfēi", "coffee"), null!] }] }));
        Assert.Equal(["我 在喝茶"], tidied.In[1].Also);
        Assert.Empty(tidied.In[1].Words);
    }

    [Fact]
    public void Every_sentence_is_practised_and_its_other_translations_count()
    {
        MadeSentence[] made = [Tea(), Tea("You drink tea"), Tea("We drink tea"), Tea("They drink tea"), Tea("He drinks tea")];
        for (var seed = 0; seed < 20; seed++)
        {
            var cards = made.SelectMany(s => s.ToCards()).ToList();
            var lesson = LessonPlan.FromSentences(cards, [], Both, Direction.Among(Both), _ => true, new Random(seed));
            List<Exercise> all = [];
            while (lesson.Current is { } e) { all.Add(e); lesson.Next(true); }
            Assert.Equal(8, all.Count);
            Assert.Equal(cards.Select(c => c.Meaning).Distinct().Order(), all.Take(5).Select(e => e.Tests.Meaning).Order());
            Assert.Contains(all, e => e.Kind == ExerciseKind.Listen);
            Assert.All(all.Skip(5), e => Assert.Equal(ExerciseKind.Type, e.Kind));
            Assert.All(all, e => Assert.Equal(Mark.Right, e.Marking.Check(e.Answer.Text)));
            Assert.All(all.Where(e => e.Direction.To == Direction.English), e => Assert.Equal(Mark.Right, e.Marking.Check("I am drinking tea")));
        }
        Assert.Equal(0, LessonPlan.FromSentences(Tea().ToCards(), [], Both, [], _ => true, new Random(1)).Total);
    }

    [Fact]
    public void Dropping_a_sentence_takes_out_all_its_exercises()
    {
        var cards = new[] { Tea(), Tea("You drink tea") }.SelectMany(s => s.ToCards()).ToList();
        var lesson = LessonPlan.FromSentences(cards, [], Both, Direction.Among(Both), _ => false, new Random(1));
        var gone = lesson.Current!.Tests.Meaning;
        lesson.Drop(e => e.Tests.Meaning == gone);
        Assert.Equal((0, 2), (lesson.Done, lesson.Total));
        while (lesson.Current is { } e) { Assert.NotEqual(gone, e.Tests.Meaning); lesson.Next(true); }
    }

    [Theory]
    [InlineData("bn", "আমি মাছের ঝোল খাই।", "মাছ", true)]
    [InlineData("bn", "আমি চাই।", "চা", false)]     // "want" is not "tea"
    [InlineData("bn", "আমি চা চাই।", "চা", true)]
    [InlineData("hi", "मुझे चाय चाहिए।", "चाय", true)]
    [InlineData("zh", "我坐地铁。", "地铁", true)]
    public void Words_are_recognised_in_sentences(string language, string sentence, string word, bool there) =>
        Assert.Equal(there, MadeSentence.Uses(sentence, new Card { Language = language, Word = word }));

    [Fact]
    public void Presets_pick_what_they_say()
    {
        Card Word(string word, string topic, string section, Progress? p = null) => new() { Id = Guid.NewGuid(), Language = "zh", Word = word, English = word, Topic = topic, Section = section, IsStarter = true, Progress = p ?? Progress.None };
        var learning = new Progress { State = CardState.Learning, Repetitions = 2 };
        List<Card> cards = [Word("水", "Food", "Everyday basics"), Word("买单", "Eating out", "Ordering and paying", learning), Word("猫", "Animals", "At home", learning with { Repetitions = 5 }), Word("狗", "Animals", "At home")];
        string Pick(string name) => string.Concat(WordPreset.All.Single(p => p.Name == name).Pick(LearningPath.Build(cards, ["zh"]), new Random(1)).Select(e => e.Title).Order(StringComparer.Ordinal));
        Assert.Equal("买单猫", Pick("Words I've started"));
        Assert.Equal("猫", Pick("Words I keep missing"));
        Assert.Equal("买单水", Pick("Ordering food"));
        Assert.Equal("", Pick("Shopping"));
    }

    [Fact]
    public void Letters_lead_to_words_that_have_them()
    {
        Card[] cards = [new() { Language = "zh", Word = "喝", English = "to drink" }, new() { Language = "zh", Word = "吃饭", English = "to eat" }, new() { Language = "zh", Word = "山", English = "mountain" }];
        var body = Letters.In("zh").First(g => g.Name == "People and body");
        Assert.Single(Letters.Words(body, "zh", cards));     // one for 口, and not a second
        Assert.Equal("山", Assert.Single(Letters.Words(Letters.In("zh").First(g => g.Name == "Nature"), "zh", cards)).Word);
    }

    // Claude, answered by a stand-in so that nothing is sent or billed

    sealed class StandIn(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public JsonElement Sent;
        public HttpRequestMessage? Request;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancel)
        {
            Request = request;
            Sent = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(cancel)).RootElement;
            return new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        }
    }

    static string Reply(string text, string stop = "end_turn") => JsonSerializer.Serialize(new
    {
        id = "msg_1", type = "message", role = "assistant", model = "claude-opus-5-6", stop_reason = stop, stop_sequence = (string?)null,
        content = new object[] { new { type = "thinking", thinking = "", signature = "x" }, new { type = "text", text } },
        usage = new { input_tokens = 10, output_tokens = 20 }
    });

    static ClaudeWriter Writer(StandIn standIn) =>
        new(new ConfigurationBuilder().AddInMemoryCollection([new("Claude:ApiKey", "not-a-real-key")]).Build(), NullLogger<ClaudeWriter>.Instance, new HttpClient(standIn));

    static readonly SentenceBrief Brief = new(Both, [new() { Language = "zh", Word = "茶", Pronunciation = "chá", English = "tea", Topic = "Food", Section = "Everyday basics" }], [new() { Language = "bn", Word = "আমি", English = "I" }], ["I like tea"]);

    [Fact]
    public async Task Claude_gets_the_words_and_its_sentences_come_back()
    {
        var standIn = new StandIn(HttpStatusCode.OK, Reply(JsonSerializer.Serialize(new { sentences = new[] { Tea() } }, JsonSerializerOptions.Web)));
        var made = await Writer(standIn).WriteAsync(Brief, default);
        Assert.Equal("I drink tea", Assert.Single(Usable([.. made])).English);

        Assert.Equal("api.anthropic.com", standIn.Request!.RequestUri!.Host);
        Assert.Contains("not-a-real-key", string.Join('\n', standIn.Request.Headers.Select(h => $"{h.Key}: {string.Join(',', h.Value)}")));
        Assert.Equal("claude-opus-5-6", standIn.Sent.GetProperty("model").GetString());
        Assert.Equal("default", standIn.Sent.GetProperty("fallbacks").GetString());
        Assert.Equal("medium", standIn.Sent.GetProperty("output_config").GetProperty("effort").GetString());
        var schema = standIn.Sent.GetProperty("output_config").GetProperty("format").GetProperty("schema");
        Assert.Equal(["english", "alsoEnglish", "in", "note"], schema.GetProperty("properties").GetProperty("sentences").GetProperty("items").GetProperty("required").EnumerateArray().Select(e => e.GetString()));
        var message = standIn.Sent.GetProperty("messages")[0].GetProperty("content").ToString();
        Assert.All(["茶", "Everyday basics", "আমি", "I like tea"], part => Assert.Contains(part, message));
    }

    [Theory]
    [InlineData(HttpStatusCode.OK, "refusal", "did not finish")]
    [InlineData(HttpStatusCode.OK, "max_tokens", "did not finish")]
    [InlineData(HttpStatusCode.OK, "end_turn", "could not be read")]
    [InlineData(HttpStatusCode.Unauthorized, "", "API key")]
    [InlineData(HttpStatusCode.TooManyRequests, "", "Try again later")]
    [InlineData(HttpStatusCode.BadRequest, "", "credit")]
    [InlineData(HttpStatusCode.InternalServerError, "", "Could not reach")]
    public async Task When_Claude_fails_the_learner_is_told_why(HttpStatusCode status, string stop, string part)
    {
        var body = stop != "" ? Reply("{\"sentences\": [", stop) : """{"type":"error","error":{"type":"some_error","message":"no"}}""";
        var e = await Assert.ThrowsAsync<SentenceException>(() => Writer(new(status, body)).WriteAsync(Brief, default));
        Assert.Contains(part, e.Message);
    }
}
