using LeavenOps.Api.Shared.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LeavenOps.Api.Modules.Expenses;

// Someone the business pays (the baker, a helper, the landlord). Wages are grouped by person for
// "Le debes $X" and "Pagar semana". Deactivated, never deleted.
public class Person : IHasTimestamps
{
    public const int NameMaxLength = 80;
    public const int NotesMaxLength = 500;

    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required string Name { get; set; }
    public required string NameKey { get; set; }

    // Usual daily pay: fills the amount of a wage expense and the suggested rest day.
    public decimal? DailyRate { get; set; }
    public string? Notes { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class PersonConfiguration : IEntityTypeConfiguration<Person>
{
    public void Configure(EntityTypeBuilder<Person> builder)
    {
        builder.ToTable("people", t => t.HasCheckConstraint("ck_people_daily_rate", "daily_rate IS NULL OR daily_rate > 0"));
        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.Property(p => p.Name).HasMaxLength(Person.NameMaxLength);
        builder.Property(p => p.NameKey).HasMaxLength(Person.NameMaxLength);
        builder.HasIndex(p => p.NameKey).IsUnique();
        builder.Property(p => p.DailyRate).HasPrecision(12, 2);
        builder.Property(p => p.Notes).HasMaxLength(Person.NotesMaxLength);
    }
}
