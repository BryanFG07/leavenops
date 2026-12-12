using LeavenOps.Api.Shared.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LeavenOps.Api.Modules.Expenses;

// A monthly template ("Renta del local"). It only proposes the expense; the admin confirms it.
public class RecurringExpense : IHasTimestamps
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid CategoryId { get; set; }
    public ExpenseCategory Category { get; set; } = null!;
    public required string Description { get; set; }
    public decimal SuggestedAmount { get; set; }
    public int DayOfMonth { get; set; }
    public string? Payee { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

// "Omitir este mes": the template is not proposed again for that month.
public class RecurringExpenseSkip
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid RecurringExpenseId { get; init; }
    public required string Period { get; init; }
    public Guid CreatedById { get; init; }
    public DateTime CreatedAt { get; init; }
}

public class RecurringExpenseConfiguration : IEntityTypeConfiguration<RecurringExpense>
{
    public void Configure(EntityTypeBuilder<RecurringExpense> builder)
    {
        builder.ToTable("recurring_expenses", t =>
        {
            t.HasCheckConstraint("ck_recurring_expenses_amount", "suggested_amount > 0");
            t.HasCheckConstraint("ck_recurring_expenses_day", "day_of_month BETWEEN 1 AND 28");
        });
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.Description).HasMaxLength(Expense.DescriptionMaxLength);
        builder.Property(r => r.Payee).HasMaxLength(Expense.PayeeMaxLength);
        builder.Property(r => r.SuggestedAmount).HasPrecision(12, 2);
        builder.HasOne(r => r.Category).WithMany().HasForeignKey(r => r.CategoryId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class RecurringExpenseSkipConfiguration : IEntityTypeConfiguration<RecurringExpenseSkip>
{
    public void Configure(EntityTypeBuilder<RecurringExpenseSkip> builder)
    {
        builder.ToTable("recurring_expense_skips");
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.Period).HasMaxLength(7);
        builder.HasIndex(s => new { s.RecurringExpenseId, s.Period }).IsUnique();
        builder.HasOne<RecurringExpense>().WithMany().HasForeignKey(s => s.RecurringExpenseId).OnDelete(DeleteBehavior.Restrict);
    }
}
