using System.Text;

namespace LanguageApp.Core;

public enum AnswerMatch { None, Script, Sound }

/// <summary>Compares a typed answer with a card. Only advice: the learner still grades themselves.</summary>
public static class Answers
{
    public static AnswerMatch Check(string typed, Card card)
    {
        var script = Squash(typed);
        if (script == "") return AnswerMatch.None;
        if (script == Squash(card.Word)) return AnswerMatch.Script;
        return Flatten(typed) == Flatten(card.Pronunciation) ? AnswerMatch.Sound : AnswerMatch.None;
    }

    /// <summary>Lower case, with no spaces, punctuation or tone marks.</summary>
    public static string Flatten(string s) => Squash(WithoutTones(s));

    static string Squash(string s) =>
        string.Concat(s.Normalize(NormalizationForm.FormC).ToLowerInvariant().Where(c => !char.IsWhiteSpace(c) && !char.IsPunctuation(c)));

    /// <summary>Drops the Latin accents only: Bangla vowel signs are combining marks too, and matter.</summary>
    static string WithoutTones(string s) =>
        string.Concat(s.Normalize(NormalizationForm.FormD).Where(c => c is < '\u0300' or > '\u036f'));
}
