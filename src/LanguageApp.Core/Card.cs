namespace LanguageApp.Core;

public enum CardState { New, Learning, Review }

public enum CardKind { Word, Sentence }

public enum Grade { Again, Hard, Good, Easy }

/// <summary>Where one card stands in the learner's schedule. Replaced as a whole, never changed in place.</summary>
public sealed record Progress
{
    public static readonly Progress None = new();

    public CardState State { get; init; }
    /// <summary>0 or 1: which of the two short learning steps the card is on.</summary>
    public int Step { get; init; }
    public int IntervalDays { get; init; }
    public double Ease { get; init; } = Scheduler.StartingEase;
    public int Lapses { get; init; }
    public int Repetitions { get; init; }
    /// <summary>The learner's local day on which the card was first answered.</summary>
    public DateOnly? FirstStudied { get; init; }
    /// <summary>When a learning card comes back. Null in any other state.</summary>
    public DateTime? DueAtUtc { get; init; }
    /// <summary>The learner's local day on which a review card comes back. Null in any other state.</summary>
    public DateOnly? DueOn { get; init; }
}

/// <summary>One word or sentence in one language, with its own progress. Cards that say the same thing share a <see cref="Meaning"/>.</summary>
public sealed class Card
{
    public const int MaxText = 200, MaxExample = 1000, MaxMeaning = 60, MaxAccepted = 4000;

    public Guid Id { get; set; }
    /// <summary>"bn" or "zh".</summary>
    public string Language { get; set; } = "";
    /// <summary>What the card says, whichever language it says it in: "dog" links কুকুর and 狗. Empty when it stands alone.</summary>
    public string Meaning { get; set; } = "";
    /// <summary>How the languages differ here, in grammar or custom.</summary>
    public string Note { get; set; } = "";
    /// <summary>Other right answers in the card's own language, one to a line, in script or romanised.</summary>
    public string Accepted { get; set; } = "";
    /// <summary>Other right answers in English, one to a line.</summary>
    public string AcceptedEnglish { get; set; } = "";
    /// <summary>The languages do not say quite the same here, so do not translate straight from one to the other.</summary>
    public bool Apart { get; set; }
    public CardKind Kind { get; set; }
    /// <summary>The name of the module the card is in.</summary>
    public string Topic { get; set; } = "";
    public string Word { get; set; } = "";
    public string Pronunciation { get; set; } = "";
    public string English { get; set; } = "";
    public string Example { get; set; } = "";
    public string ExampleEnglish { get; set; } = "";
    public bool IsStarter { get; set; }
    /// <summary>Order among the starter cards.</summary>
    public int Position { get; set; }
    public DateTime AddedUtc { get; set; }
    public Progress Progress { get; set; } = Progress.None;
    /// <summary>Goes up with every save, so a stale device cannot overwrite newer work.</summary>
    public int Version { get; set; }
}

/// <summary>The parts of a card the learner can type. Meaning only counts for a new card.</summary>
public sealed record CardText(string Language, string Topic, string Word, string Pronunciation, string English,
    string Example = "", string ExampleEnglish = "", CardKind Kind = CardKind.Word, string Meaning = "");

public sealed record EditCard(CardText Text, int Version);

public sealed record SaveProgress(Progress Progress, int Version);

/// <summary>An answer the learner says is right too.</summary>
public sealed record AcceptAnswer(string Text, bool IsEnglish, int Version);

public sealed class LearnerSettings
{
    public const int MaxNewCardsPerDay = 100;

    public int Id { get; set; } = 1;
    /// <summary>For each language separately.</summary>
    public int NewCardsPerDay { get; set; } = 10;
    /// <summary>Which edition of the starter cards this database has. Kept by the server.</summary>
    public int ContentVersion { get; set; }
}
