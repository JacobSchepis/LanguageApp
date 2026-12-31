using LanguageApp.Core;

namespace LanguageApp.Sentences;

/// <param name="Words">The words the learner chose, in every language asked for.</param>
/// <param name="Known">Other words they have started, as good filling.</param>
/// <param name="Avoid">The English of sentences they have just seen.</param>
public sealed record SentenceBrief(string[] Languages, IReadOnlyList<Card> Words, IReadOnlyList<Card> Known, string[] Avoid);

/// <summary>Writes sentences from words. What it returns still has to go through <see cref="MadeSentence.Usable"/>.</summary>
public interface ISentenceWriter
{
    bool IsSample { get; }
    /// <exception cref="SentenceException">It did not work, with a reason to show the learner.</exception>
    Task<IReadOnlyList<MadeSentence>> WriteAsync(SentenceBrief brief, CancellationToken cancel);
}

public sealed class SentenceException(string message, Exception? inner = null) : Exception(message, inner);

public static class SentenceSetup
{
    /// <summary>
    /// Claude writes the sentences once there is a key in Claude:ApiKey. It is read from the app's own settings only, never from
    /// ANTHROPIC_API_KEY or a sign-in on the machine, so that the app cannot run up costs by accident.
    /// </summary>
    public static void AddSentences(this IServiceCollection services)
    {
        services.AddSingleton<ClaudeWriter>();
        services.AddScoped<SampleWriter>();
        services.AddScoped<ISentenceWriter>(s => string.IsNullOrWhiteSpace(s.GetRequiredService<IConfiguration>()["Claude:ApiKey"])
            ? s.GetRequiredService<SampleWriter>() : s.GetRequiredService<ClaudeWriter>());
    }
}
