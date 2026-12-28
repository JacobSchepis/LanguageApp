namespace LanguageApp.Core;

public enum CardState { New, Learning, Review }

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

public sealed class Card
{
    public const int MaxText = 200, MaxExample = 1000;

    public Guid Id { get; set; }
    /// <summary>"bn" or "zh".</summary>
    public string Language { get; set; } = "";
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

/// <summary>The parts of a card the learner can type.</summary>
public sealed record CardText(string Language, string Topic, string Word, string Pronunciation, string English,
    string Example = "", string ExampleEnglish = "");

public sealed record EditCard(CardText Text, int Version);

public sealed record SaveProgress(Progress Progress, int Version);

public sealed class LearnerSettings
{
    public const int MaxNewCardsPerDay = 100;

    public int Id { get; set; } = 1;
    /// <summary>For each language separately.</summary>
    public int NewCardsPerDay { get; set; } = 10;
}
