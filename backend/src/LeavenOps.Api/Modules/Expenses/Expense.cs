using LeavenOps.Api.Modules.Auth;
using LeavenOps.Api.Modules.Catalog;
using LeavenOps.Api.Modules.Sales;
using LeavenOps.Api.Shared.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LeavenOps.Api.Modules.Expenses;

public class ExpenseCategory : IHasTimestamps
{
    public const int NameMaxLength = 60;

    // The seeded "Sueldos" category (may be renamed). Only wages have a payee week, a rest day and
    // "Pagar semana"; other pending expenses are paid one by one.
    public static readonly Guid WagesId = Guid.Parse("019ac8a0-0000-7000-8000-000000000005");

    public bool IsWages => Id == WagesId;

    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required string Name { get; set; }
    public required string NameKey { get; set; }

    // Operating expenses count against profit; non-operating ones (owner withdrawals) are shown apart.
    public string Type { get; set; } = ExpenseCategoryType.Operating;
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public static class ExpenseCategoryType
{
    public const string Operating = "operating";
    public const string NonOperating = "non_operating";

    public static bool IsValid(string? type) => type is Operating or NonOperating;
}

// A confirmed expense is never deleted: it is cancelled with a reason. Its amount is fixed; what
// changes over time is how much of it has been paid (expense_payments).
public class Expense
{
    public const int DescriptionMaxLength = 200;
    public const int PayeeMaxLength = 80;
    public const int NotesMaxLength = 500;
    public const int ReasonMaxLength = 300;

    public Guid Id { get; init; } = Guid.CreateVersion7();
    public int Number { get; init; }
    public DateOnly IncurredOn { get; init; }
    public Guid CategoryId { get; init; }
    public ExpenseCategory Category { get; init; } = null!;
    public required string Description { get; set; }
    public decimal Amount { get; init; }

    // Who is paid (Gastos → Personas). Payee keeps the name the expense was paid under, like a sale
    // keeps the product name. Wages are grouped by PersonId ("Le debes $X").
    public Guid? PersonId { get; set; }
    public Person? Person { get; set; }
    public string? Payee { get; set; }
    public Guid? SupplierId { get; init; }
    public Supplier? Supplier { get; init; }

    public string Kind { get; init; } = ExpenseKind.Regular;
    public decimal PaidAmount { get; set; }
    public string PaymentStatus { get; set; } = ExpensePaymentStatus.Pending;

    // Set when the expense was created from a cashier's withdrawal ("Convertir en gasto").
    public Guid? SourceCashMovementId { get; init; }
    public Guid? RecurringExpenseId { get; init; }
    public string? Period { get; init; }

    public string? Notes { get; set; }
    public string Status { get; set; } = ExpenseStatus.Confirmed;
    public DateTime? CancelledAt { get; set; }
    public Guid? CancelledById { get; set; }
    public User? CancelledBy { get; set; }
    public string? CancelReason { get; set; }
    public Guid IdempotencyKey { get; init; }
    public Guid CreatedById { get; init; }
    public User CreatedBy { get; init; } = null!;
    public DateTime CreatedAt { get; init; }
    public List<ExpensePayment> Payments { get; init; } = [];

    public decimal Balance => Amount - PaidAmount;

    public string Folio => FormatFolio(Number);

    public static string FormatFolio(int number) => $"G-{number:D6}";

    public void ApplyPayment(decimal amount)
    {
        PaidAmount += amount;
        PaymentStatus = PaidAmount == 0 ? ExpensePaymentStatus.Pending
            : PaidAmount < Amount ? ExpensePaymentStatus.Partial
            : ExpensePaymentStatus.Paid;
    }
}

public class ExpensePayment
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid ExpenseId { get; init; }
    public DateOnly PaidOn { get; init; }
    public decimal Amount { get; init; }
    public required string Method { get; init; }

    // The register withdrawal this payment came out of, if any. One withdrawal can cover several
    // payments when a whole week is paid at once (same PaymentGroupId).
    public Guid? CashMovementId { get; init; }
    public Guid? PaymentGroupId { get; init; }
    public Guid CreatedById { get; init; }
    public User CreatedBy { get; init; } = null!;
    public DateTime CreatedAt { get; init; }
}

public static class ExpenseKind
{
    public const string Regular = "regular";
    public const string RestDay = "rest_day";

    public static bool IsValid(string? kind) => kind is Regular or RestDay;
}

public static class ExpenseStatus
{
    public const string Confirmed = "confirmed";
    public const string Cancelled = "cancelled";
}

public static class ExpensePaymentStatus
{
    public const string Pending = "pending";
    public const string Partial = "partial";
    public const string Paid = "paid";

    public static bool IsValid(string? status) => status is Pending or Partial or Paid;
}

public static class ExpensePaymentMethod
{
    public const string Cash = "cash";
    public const string Transfer = "transfer";
    public const string Card = "card";

    public static bool IsValid(string? method) => method is Cash or Transfer or Card;
}

public class ExpenseCategoryConfiguration : IEntityTypeConfiguration<ExpenseCategory>
{
    public void Configure(EntityTypeBuilder<ExpenseCategory> builder)
    {
        builder.ToTable("expense_categories", t =>
            t.HasCheckConstraint("ck_expense_categories_type", "type IN ('operating', 'non_operating')"));
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.Name).HasMaxLength(ExpenseCategory.NameMaxLength);
        builder.Property(c => c.NameKey).HasMaxLength(ExpenseCategory.NameMaxLength);
        builder.HasIndex(c => c.NameKey).IsUnique();
        builder.Property(c => c.Type).HasMaxLength(20);
        builder.Ignore(c => c.IsWages);

        // Initial categories approved by the owner (docs/e4-expenses.md, P3). Editable afterwards.
        builder.HasData(
            Seed("019ac8a0-0000-7000-8000-000000000001", "Renta", "renta", ExpenseCategoryType.Operating, 1),
            Seed("019ac8a0-0000-7000-8000-000000000002", "Luz", "luz", ExpenseCategoryType.Operating, 2),
            Seed("019ac8a0-0000-7000-8000-000000000003", "Agua", "agua", ExpenseCategoryType.Operating, 3),
            Seed("019ac8a0-0000-7000-8000-000000000004", "Gas", "gas", ExpenseCategoryType.Operating, 4),
            Seed("019ac8a0-0000-7000-8000-000000000005", "Sueldos", "sueldos", ExpenseCategoryType.Operating, 5),
            Seed("019ac8a0-0000-7000-8000-000000000006", "Internet y teléfono", "internet y telefono", ExpenseCategoryType.Operating, 6),
            Seed("019ac8a0-0000-7000-8000-000000000007", "Limpieza", "limpieza", ExpenseCategoryType.Operating, 7),
            Seed("019ac8a0-0000-7000-8000-000000000008", "Mantenimiento", "mantenimiento", ExpenseCategoryType.Operating, 8),
            Seed("019ac8a0-0000-7000-8000-000000000009", "Otros", "otros", ExpenseCategoryType.Operating, 9),
            Seed("019ac8a0-0000-7000-8000-000000000010", "Retiro del dueño", "retiro del dueno", ExpenseCategoryType.NonOperating, 10));
    }

    private static readonly DateTime SeededAt = new(2026, 11, 28, 0, 0, 0, DateTimeKind.Utc);

    private static ExpenseCategory Seed(string id, string name, string key, string type, int order) => new()
    {
        Id = Guid.Parse(id), Name = name, NameKey = key, Type = type, SortOrder = order, CreatedAt = SeededAt, UpdatedAt = SeededAt,
    };
}

public class ExpenseConfiguration : IEntityTypeConfiguration<Expense>
{
    public void Configure(EntityTypeBuilder<Expense> builder)
    {
        builder.ToTable("expenses", t =>
        {
            t.HasCheckConstraint("ck_expenses_amounts", "amount > 0 AND paid_amount >= 0 AND paid_amount <= amount");
            t.HasCheckConstraint("ck_expenses_payment_status",
                "(payment_status = 'pending' AND paid_amount = 0) OR (payment_status = 'partial' AND paid_amount > 0 AND paid_amount < amount) "
                + "OR (payment_status = 'paid' AND paid_amount = amount)");
            t.HasCheckConstraint("ck_expenses_status", "status IN ('confirmed', 'cancelled')");
            t.HasCheckConstraint("ck_expenses_kind", "kind IN ('regular', 'rest_day')");
            t.HasCheckConstraint("ck_expenses_cancellation",
                "(status = 'cancelled') = (cancelled_at IS NOT NULL AND cancelled_by_id IS NOT NULL AND cancel_reason IS NOT NULL)");
        });
        builder.Property(e => e.Id).ValueGeneratedNever();
        builder.Property(e => e.Number).UseIdentityByDefaultColumn();
        builder.HasIndex(e => e.Number).IsUnique();
        builder.HasIndex(e => e.IdempotencyKey).IsUnique();
        builder.HasIndex(e => e.IncurredOn);
        builder.HasIndex(e => e.PersonId);
        // A withdrawal becomes at most one confirmed expense.
        builder.HasIndex(e => e.SourceCashMovementId).IsUnique()
            .HasFilter("source_cash_movement_id IS NOT NULL AND status = 'confirmed'")
            .HasDatabaseName("ix_expenses_source_cash_movement");
        // A recurring template produces at most one confirmed expense per month.
        builder.HasIndex(e => new { e.RecurringExpenseId, e.Period }).IsUnique()
            .HasFilter("recurring_expense_id IS NOT NULL AND status = 'confirmed'")
            .HasDatabaseName("ix_expenses_recurring_period");
        builder.Property(e => e.Description).HasMaxLength(Expense.DescriptionMaxLength);
        builder.Property(e => e.Payee).HasMaxLength(Expense.PayeeMaxLength);
        builder.Property(e => e.Amount).HasPrecision(12, 2);
        builder.Property(e => e.PaidAmount).HasPrecision(12, 2);
        builder.Property(e => e.PaymentStatus).HasMaxLength(20);
        builder.Property(e => e.Kind).HasMaxLength(20);
        builder.Property(e => e.Status).HasMaxLength(20);
        builder.Property(e => e.Period).HasMaxLength(8);
        builder.Property(e => e.Notes).HasMaxLength(Expense.NotesMaxLength);
        builder.Property(e => e.CancelReason).HasMaxLength(Expense.ReasonMaxLength);
        builder.Ignore(e => e.Folio);
        builder.Ignore(e => e.Balance);
        builder.HasOne(e => e.Category).WithMany().HasForeignKey(e => e.CategoryId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(e => e.Supplier).WithMany().HasForeignKey(e => e.SupplierId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(e => e.Person).WithMany().HasForeignKey(e => e.PersonId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CashMovement>().WithMany().HasForeignKey(e => e.SourceCashMovementId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<RecurringExpense>().WithMany().HasForeignKey(e => e.RecurringExpenseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(e => e.CreatedBy).WithMany().HasForeignKey(e => e.CreatedById).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(e => e.CancelledBy).WithMany().HasForeignKey(e => e.CancelledById).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(e => e.Payments).WithOne().HasForeignKey(p => p.ExpenseId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class ExpensePaymentConfiguration : IEntityTypeConfiguration<ExpensePayment>
{
    public void Configure(EntityTypeBuilder<ExpensePayment> builder)
    {
        builder.ToTable("expense_payments", t =>
        {
            t.HasCheckConstraint("ck_expense_payments_amount", "amount > 0");
            t.HasCheckConstraint("ck_expense_payments_method", "method IN ('cash', 'transfer', 'card')");
            t.HasCheckConstraint("ck_expense_payments_cash", "cash_movement_id IS NULL OR method = 'cash'");
        });
        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.Property(p => p.Amount).HasPrecision(12, 2);
        builder.Property(p => p.Method).HasMaxLength(20);
        builder.HasIndex(p => p.ExpenseId);
        builder.HasIndex(p => p.CashMovementId);
        builder.HasOne<CashMovement>().WithMany().HasForeignKey(p => p.CashMovementId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(p => p.CreatedBy).WithMany().HasForeignKey(p => p.CreatedById).OnDelete(DeleteBehavior.Restrict);
    }
}
