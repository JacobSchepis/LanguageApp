using LanguageApp.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace LanguageApp.Data;

/// <summary>What the server remembers about this database. One row.</summary>
public sealed class LearnerSettings
{
    public int Id { get; set; } = 1;
    /// <summary>Which edition of the starter cards it has.</summary>
    public int ContentVersion { get; set; }
}

public class AppDb(DbContextOptions<AppDb> options) : DbContext(options)
{
    public DbSet<Card> Cards => Set<Card>();
    public DbSet<LearnerSettings> Settings => Set<LearnerSettings>();

    protected override void ConfigureConventions(ModelConfigurationBuilder c) =>
        c.Properties<DateTime>().HaveConversion<UtcConverter>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Card>(card =>
        {
            card.Property(c => c.Id).ValueGeneratedNever();
            card.Property(c => c.Language).HasMaxLength(2);
            card.Property(c => c.Topic).HasMaxLength(Card.MaxText);
            card.Property(c => c.Section).HasMaxLength(Card.MaxText);
            card.Property(c => c.Meaning).HasMaxLength(Card.MaxMeaning);
            card.Property(c => c.Note).HasMaxLength(Card.MaxExample);
            card.Property(c => c.Accepted).HasMaxLength(Card.MaxAccepted);
            card.Property(c => c.AcceptedEnglish).HasMaxLength(Card.MaxAccepted);
            card.Property(c => c.Word).HasMaxLength(Card.MaxText);
            card.Property(c => c.Pronunciation).HasMaxLength(Card.MaxText);
            card.Property(c => c.English).HasMaxLength(Card.MaxText);
            card.Property(c => c.Example).HasMaxLength(Card.MaxExample);
            card.Property(c => c.ExampleEnglish).HasMaxLength(Card.MaxExample);
            card.Property(c => c.Version).IsConcurrencyToken();
            card.ComplexProperty(c => c.Progress);
        });
        model.Entity<LearnerSettings>().Property(s => s.Id).ValueGeneratedNever();
    }

    /// <summary>Databases drop the "UTC" label, and without it the browser would read the time as local.</summary>
    class UtcConverter() : ValueConverter<DateTime, DateTime>(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
}
