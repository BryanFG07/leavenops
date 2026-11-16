using LeavenOps.Api.Modules.Auth;
using LeavenOps.Api.Shared.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LeavenOps.Api.Modules.Sales;

// One cash register per business day (P10). Only one can be open at a time; a closed one
// accepts no more sales or movements and keeps its close-out figures.
public class CashSession
{
    public const int NotesMaxLength = 500;

    public Guid Id { get; init; } = Guid.CreateVersion7();
    public int Number { get; init; }
    public DateOnly BusinessDate { get; init; }
    public DateTime OpenedAt { get; init; }
    public Guid OpenedById { get; init; }
    public User OpenedBy { get; init; } = null!;
    public decimal OpeningAmount { get; init; }
    public string Status { get; set; } = CashSessionStatus.Open;
    public DateTime? ClosedAt { get; set; }
    public Guid? ClosedById { get; set; }
    public User? ClosedBy { get; set; }
    public decimal? ExpectedCash { get; set; }
    public decimal? CountedCash { get; set; }
    public decimal? Difference { get; set; }
    public string? Notes { get; set; }

    public string Folio => FormatFolio(Number);

    public static string FormatFolio(int number) => $"K-{number:D6}";
}

public static class CashSessionStatus
{
    public const string Open = "open";
    public const string Closed = "closed";
}

// Cash taken out of (withdrawal) or put into (deposit) the register outside of sales. Append-only.
public class CashMovement
{
    public const int ReasonMaxLength = 300;

    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid CashSessionId { get; init; }
    public required string Type { get; init; }
    public decimal Amount { get; init; }
    public required string Reason { get; init; }
    public Guid CreatedById { get; init; }
    public User CreatedBy { get; init; } = null!;
    public DateTime CreatedAt { get; init; }
}

public static class CashMovementType
{
    public const string Withdrawal = "withdrawal";
    public const string Deposit = "deposit";

    public static bool IsValid(string? type) => type is Withdrawal or Deposit;
}

public class CashSessionConfiguration : IEntityTypeConfiguration<CashSession>
{
    public void Configure(EntityTypeBuilder<CashSession> builder)
    {
        builder.ToTable("cash_sessions", t =>
        {
            t.HasCheckConstraint("ck_cash_sessions_status", "status IN ('open', 'closed')");
            t.HasCheckConstraint("ck_cash_sessions_opening_amount", "opening_amount >= 0");
            t.HasCheckConstraint("ck_cash_sessions_counted_cash", "counted_cash IS NULL OR counted_cash >= 0");
            t.HasCheckConstraint("ck_cash_sessions_closed",
                "(status = 'closed') = (closed_at IS NOT NULL AND closed_by_id IS NOT NULL AND expected_cash IS NOT NULL "
                + "AND counted_cash IS NOT NULL AND difference IS NOT NULL)");
        });
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.Number).UseIdentityByDefaultColumn();
        builder.HasIndex(s => s.Number).IsUnique();
        builder.HasIndex(s => s.BusinessDate);
        // At most one open register.
        builder.HasIndex(s => s.Status).IsUnique().HasFilter("status = 'open'").HasDatabaseName("ix_cash_sessions_single_open");
        builder.Property(s => s.Status).HasMaxLength(10);
        builder.Property(s => s.OpeningAmount).HasPrecision(12, 2);
        builder.Property(s => s.ExpectedCash).HasPrecision(12, 2);
        builder.Property(s => s.CountedCash).HasPrecision(12, 2);
        builder.Property(s => s.Difference).HasPrecision(12, 2);
        builder.Property(s => s.Notes).HasMaxLength(CashSession.NotesMaxLength);
        builder.Ignore(s => s.Folio);
        builder.HasOne(s => s.OpenedBy).WithMany().HasForeignKey(s => s.OpenedById).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(s => s.ClosedBy).WithMany().HasForeignKey(s => s.ClosedById).OnDelete(DeleteBehavior.Restrict);
    }
}

public class CashMovementConfiguration : IEntityTypeConfiguration<CashMovement>
{
    public void Configure(EntityTypeBuilder<CashMovement> builder)
    {
        builder.ToTable("cash_movements", t =>
        {
            t.HasCheckConstraint("ck_cash_movements_type", "type IN ('withdrawal', 'deposit')");
            t.HasCheckConstraint("ck_cash_movements_amount", "amount > 0");
        });
        builder.Property(m => m.Id).ValueGeneratedNever();
        builder.Property(m => m.Type).HasMaxLength(20);
        builder.Property(m => m.Amount).HasPrecision(12, 2);
        builder.Property(m => m.Reason).HasMaxLength(CashMovement.ReasonMaxLength);
        builder.HasIndex(m => m.CashSessionId);
        builder.HasOne<CashSession>().WithMany().HasForeignKey(m => m.CashSessionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(m => m.CreatedBy).WithMany().HasForeignKey(m => m.CreatedById).OnDelete(DeleteBehavior.Restrict);
    }
}
