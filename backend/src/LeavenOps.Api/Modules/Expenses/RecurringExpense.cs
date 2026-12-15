using LeavenOps.Api.Shared.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LeavenOps.Api.Modules.Expenses;

// A monthly or weekly template ("Renta del local", "Gas cada lunes"). It only proposes the
// expense; the admin confirms it.
public class RecurringExpense : IHasTimestamps
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid CategoryId { get; set; }
    public ExpenseCategory Category { get; set; } = null!;
    public required string Description { get; set; }
    public decimal SuggestedAmount { get; set; }
    public string Frequency { get; set; } = RecurringFrequency.Monthly;

    // Monthly: day of the month (1-28). Weekly: ISO day of the week (1 = Monday ... 7 = Sunday).
    public int? DayOfMonth { get; set; }
    public int? DayOfWeek { get; set; }
    public Guid? PersonId { get; set; }
    public Person? Person { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

// "Omitir este mes / esta semana": the template is not proposed again for that period.
public class RecurringExpenseSkip
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid RecurringExpenseId { get; init; }
    public required string Period { get; init; }
    public Guid CreatedById { get; init; }
    public DateTime CreatedAt { get; init; }
}

public static class RecurringFrequency
{
    public const string Monthly = "monthly";
    public const string Weekly = "weekly";

    public static bool IsValid(string? frequency) => frequency is Monthly or Weekly;

    // The period a date belongs to: "2026-12" for monthly, ISO week "2026-W51" for weekly
    // (weeks run Monday to Sunday).
    public static string PeriodOf(string frequency, DateOnly date) => frequency == Weekly
        ? $"{System.Globalization.ISOWeek.GetYear(date.ToDateTime(TimeOnly.MinValue))}-W{System.Globalization.ISOWeek.GetWeekOfYear(date.ToDateTime(TimeOnly.MinValue)):D2}"
        : date.ToString("yyyy-MM");

    // ISO day of the week: 1 = Monday ... 7 = Sunday.
    public static int IsoDay(DateOnly date) => date.DayOfWeek == System.DayOfWeek.Sunday ? 7 : (int)date.DayOfWeek;
}

public class RecurringExpenseConfiguration : IEntityTypeConfiguration<RecurringExpense>
{
    public void Configure(EntityTypeBuilder<RecurringExpense> builder)
    {
        builder.ToTable("recurring_expenses", t =>
        {
            t.HasCheckConstraint("ck_recurring_expenses_amount", "suggested_amount > 0");
            t.HasCheckConstraint("ck_recurring_expenses_day",
                "(frequency = 'monthly' AND day_of_month BETWEEN 1 AND 28 AND day_of_week IS NULL) "
                + "OR (frequency = 'weekly' AND day_of_week BETWEEN 1 AND 7 AND day_of_month IS NULL)");
        });
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.Description).HasMaxLength(Expense.DescriptionMaxLength);
        builder.HasOne(r => r.Person).WithMany().HasForeignKey(r => r.PersonId).OnDelete(DeleteBehavior.Restrict);
        builder.Property(r => r.SuggestedAmount).HasPrecision(12, 2);
        builder.Property(r => r.Frequency).HasMaxLength(10).HasDefaultValue(RecurringFrequency.Monthly);
        builder.HasOne(r => r.Category).WithMany().HasForeignKey(r => r.CategoryId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class RecurringExpenseSkipConfiguration : IEntityTypeConfiguration<RecurringExpenseSkip>
{
    public void Configure(EntityTypeBuilder<RecurringExpenseSkip> builder)
    {
        builder.ToTable("recurring_expense_skips");
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.Period).HasMaxLength(8);
        builder.HasIndex(s => new { s.RecurringExpenseId, s.Period }).IsUnique();
        builder.HasOne<RecurringExpense>().WithMany().HasForeignKey(s => s.RecurringExpenseId).OnDelete(DeleteBehavior.Restrict);
    }
}
