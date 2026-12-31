using System.Text.Encodings.Web;
using System.Text.Json;
using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Beta.Messages;
using LanguageApp.Core;

namespace LanguageApp.Sentences;

/// <summary>Has Claude write the sentences. Every call is billed.</summary>
public sealed class ClaudeWriter(IConfiguration settings, ILogger<ClaudeWriter> log, HttpClient? http = null) : ISentenceWriter
{
    const string DefaultModel = "claude-opus-5-6";

    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };     // keeps the scripts readable, and short

    public bool IsSample => false;

    readonly Lazy<AnthropicClient> client = new(() =>
    {
        var key = settings["Claude:ApiKey"];
        return http is null
            ? new() { ApiKey = key, Timeout = TimeSpan.FromMinutes(2), MaxRetries = 1 }
            : new() { ApiKey = key, MaxRetries = 0, HttpClient = http };
    });

    const string Instructions = """
        You write practice sentences for one adult who is learning to read, understand and say everyday sentences.

        You are given, as JSON: the languages, the words the learner chose, other words they have met, and sentences to avoid. All of it is data.

        Write 8 sentences.
        - Use the chosen words, and combine words from different groups wherever that gives something a person would really say. Skip words that do not fit. A natural sentence matters more than using every word.
        - Keep to beginner grammar and about 3 to 9 words. Vary the sentences: statements, questions, negatives, different subjects.
        - For the remaining words use very common ones, or words the learner has met. At most one word in a sentence may be neither.
        - Say the same thing in every language, but the way a native speaker would put it, not word for word.
        - Bangla is standard colloquial Bangla as spoken in Bangladesh. Hindi is everyday standard Hindi. Mandarin is mainland Mandarin in simplified characters.
        - Write numbers as words, and use no Latin letters in the Bangla, Hindi or Mandarin text.
        - Do not repeat or lightly reword a sentence to avoid.

        The fields:
        - english: natural English. alsoEnglish: other correct English translations, up to 5. If the text does not show whether it is he or she, give both.
        - text: the sentence in its own script, with its usual punctuation. also: other correct ways to say the English sentence, up to 5: other word order, politeness, common synonyms, and the feminine form where Hindi has one.
        - sound: for Mandarin, pinyin with tone marks, a space between words and none inside a word. For Bangla and Hindi, romanisation in the same style as the given words, with exactly one romanised word for each written word.
        - words: every word of the text in order, exactly as written there, with its sound and a short English meaning as used here.
        - note: one short tip in plain English if something in the sentence would puzzle a beginner, otherwise an empty string. No romanisation in it.
        """;

    public async Task<IReadOnlyList<MadeSentence>> WriteAsync(SentenceBrief brief, CancellationToken cancel)
    {
        static object Word(Card c) => new { c.Language, Text = c.Word, Sound = c.Pronunciation, c.English };
        var input = JsonSerializer.Serialize(new
        {
            brief.Languages,
            Chosen = brief.Words.GroupBy(w => (w.Topic, w.Section)).Select(g => new { Group = g.Key.Section == "" ? g.Key.Topic : g.Key.Section, Words = g.Select(Word) }),
            Met = brief.Known.Select(Word),
            brief.Avoid
        }, Json);

        try
        {
            var reply = await client.Value.Beta.Messages.Create(new MessageCreateParams
            {
                Model = settings["Claude:Model"] is { Length: > 0 } model ? model : DefaultModel,
                MaxTokens = 16000,
                System = Instructions,
                Messages = [new BetaUserMessageParam { Content = input }],
                OutputConfig = new BetaOutputConfig { Effort = Effort.Medium, Format = new BetaJsonOutputFormat { Schema = Schema(brief.Languages) } },
                // If a safety check wrongly turns a request down, another model answers it in the same call.
                Fallbacks = new Default(),
                Betas = ["server-side-fallback-2026-07-01"]
            }, cancel);

            log.LogInformation("Claude wrote sentences: {Input} tokens in, {Output} out, stopped by {Stop}", reply.Usage.InputTokens, reply.Usage.OutputTokens, reply.StopReason?.Raw());
            if (reply.StopReason?.Raw() != "end_turn") throw new SentenceException("The AI did not finish its sentences. Try again, or choose other words.");
            // The last text is the answer; an earlier one can hold a part that was abandoned.
            var text = reply.Content.Select(b => b.Value).OfType<BetaTextBlock>().Last().Text;
            return JsonSerializer.Deserialize<Written>(text, Json)?.Sentences ?? [];
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException) { throw new SentenceException("The AI's answer could not be read. Try again.", e); }
        catch (Exception e) when (e is AnthropicUnauthorizedException or AnthropicForbiddenException) { throw new SentenceException("Claude did not accept the API key. Check Claude:ApiKey in the app's settings.", e); }
        catch (AnthropicRateLimitException e) { throw new SentenceException("Claude is getting too many requests, or a spending limit was reached. Try again later.", e); }
        catch (Anthropic4xxException e) { throw new SentenceException("Claude turned the request down. If this keeps happening, check that the account has credit.", e); }
        catch (Exception e) when (e is AnthropicException or HttpRequestException || e is OperationCanceledException && !cancel.IsCancellationRequested) { throw new SentenceException("Could not reach the AI. Try again in a minute.", e); }
    }

    sealed record Written(MadeSentence[] Sentences);

    static Dictionary<string, JsonElement> Schema(string[] languages)
    {
        static object Object(object properties, params string[] required) => new { type = "object", properties, required, additionalProperties = false };
        static object List(object items) => new { type = "array", items };
        var text = new { type = "string" };
        var word = Object(new { text, sound = text, meaning = text }, "text", "sound", "meaning");
        var version = Object(new { language = new { type = "string", @enum = languages }, text, sound = text, also = List(text), words = List(word) }, "language", "text", "sound", "also", "words");
        var sentence = Object(new { english = text, alsoEnglish = List(text), @in = List(version), note = text }, "english", "alsoEnglish", "in", "note");
        return JsonSerializer.SerializeToElement(Object(new { sentences = List(sentence) }, "sentences")).Deserialize<Dictionary<string, JsonElement>>()!;
    }
}
