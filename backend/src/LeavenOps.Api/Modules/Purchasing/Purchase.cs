using LeavenOps.Api.Modules.Auth;
using LeavenOps.Api.Modules.Catalog;
using LeavenOps.Api.Shared.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LeavenOps.Api.Modules.Purchasing;

// A supplier ticket. Saved purchases are never edited or deleted: errors are fixed by cancelling
// and capturing again. Only payment method and notes can be corrected, since they affect no quantity or cost.
public class Purchase : IHasTimestamps
{
    public const int NotesMaxLength = 500;
    public const int CancelReasonMaxLength = 300;

    public Guid Id { get; init; } = Guid.CreateVersion7();
    public int Number { get; init; }
    public DateOnly PurchasedOn { get; init; }
    public Guid SupplierId { get; init; }
    public Supplier Supplier { get; init; } = null!;
    public required string PaymentMethod { get; set; }
    public decimal Total { get; init; }
    public string Status { get; set; } = PurchaseStatus.Confirmed;
    public DateTime? CancelledAt { get; set; }
    public Guid? CancelledById { get; set; }
    public User? CancelledBy { get; set; }
    public string? CancelReason { get; set; }
    public string? Notes { get; set; }
    public Guid CreatedById { get; init; }
    public User CreatedBy { get; init; } = null!;
    public Guid IdempotencyKey { get; init; }
    public List<PurchaseItem> Items { get; init; } = [];
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public string Folio => FormatFolio(Number);

    public static string FormatFolio(int number) => $"C-{number:D6}";
}

public class PurchaseItem
{
    public const int TextMaxLength = 60;

    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid PurchaseId { get; init; }
    public Purchase Purchase { get; init; } = null!;
    public int LineNumber { get; init; }
    public Guid IngredientId { get; init; }
    public Ingredient Ingredient { get; init; } = null!;
    public Guid? PackageId { get; init; }

    // Copies of the presentation as written on the ticket, so editing a package never rewrites history.
    public string? Brand { get; init; }
    public required string PackageName { get; init; }
    public decimal PackageSize { get; init; }
    public Guid UnitId { get; init; }
    public Unit Unit { get; init; } = null!;
    public bool IsBulk { get; init; }

    public decimal PackageCount { get; init; }
    public decimal Amount { get; init; }
    public decimal BaseQuantity { get; init; }
    public decimal UnitCost { get; init; }
    public decimal PackagePrice { get; init; }
}

public static class PaymentMethod
{
    public const string Cash = "cash";
    public const string Transfer = "transfer";
    public const string Card = "card";

    public static readonly IReadOnlyList<string> All = [Cash, Transfer, Card];

    public static bool IsValid(string? method) => method is not null && All.Contains(method);
}

public static class PurchaseStatus
{
    public const string Confirmed = "confirmed";
    public const string Cancelled = "cancelled";
}

public class PurchaseConfiguration : IEntityTypeConfiguration<Purchase>
{
    public void Configure(EntityTypeBuilder<Purchase> builder)
    {
        builder.ToTable("purchases", t =>
        {
            t.HasCheckConstraint("ck_purchases_payment_method", "payment_method IN ('cash', 'transfer', 'card')");
            t.HasCheckConstraint("ck_purchases_status", "status IN ('confirmed', 'cancelled')");
            t.HasCheckConstraint("ck_purchases_total", "total >= 0");
            t.HasCheckConstraint("ck_purchases_cancellation",
                "(status = 'cancelled') = (cancelled_at IS NOT NULL AND cancelled_by_id IS NOT NULL AND cancel_reason IS NOT NULL)");
        });
        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.Property(p => p.Number).UseIdentityByDefaultColumn();
        builder.HasIndex(p => p.Number).IsUnique();
        builder.HasIndex(p => p.IdempotencyKey).IsUnique();
        builder.HasIndex(p => p.PurchasedOn);
        builder.Property(p => p.PaymentMethod).HasMaxLength(20);
        builder.Property(p => p.Status).HasMaxLength(20);
        builder.Property(p => p.Total).HasPrecision(12, 2);
        builder.Property(p => p.Notes).HasMaxLength(Purchase.NotesMaxLength);
        builder.Property(p => p.CancelReason).HasMaxLength(Purchase.CancelReasonMaxLength);
        builder.Ignore(p => p.Folio);
        builder.HasOne(p => p.Supplier).WithMany().HasForeignKey(p => p.SupplierId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(p => p.CreatedBy).WithMany().HasForeignKey(p => p.CreatedById).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(p => p.CancelledBy).WithMany().HasForeignKey(p => p.CancelledById).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(p => p.Items).WithOne(i => i.Purchase).HasForeignKey(i => i.PurchaseId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class PurchaseItemConfiguration : IEntityTypeConfiguration<PurchaseItem>
{
    public void Configure(EntityTypeBuilder<PurchaseItem> builder)
    {
        builder.ToTable("purchase_items", t =>
        {
            t.HasCheckConstraint("ck_purchase_items_package_count", "package_count > 0");
            t.HasCheckConstraint("ck_purchase_items_package_size", "package_size > 0");
            t.HasCheckConstraint("ck_purchase_items_amount", "amount >= 0");
            t.HasCheckConstraint("ck_purchase_items_base_quantity", "base_quantity > 0");
        });
        builder.Property(i => i.Id).ValueGeneratedNever();
        builder.HasIndex(i => new { i.PurchaseId, i.LineNumber }).IsUnique();
        builder.HasIndex(i => i.IngredientId);
        builder.Property(i => i.Brand).HasMaxLength(PurchaseItem.TextMaxLength);
        builder.Property(i => i.PackageName).HasMaxLength(PurchaseItem.TextMaxLength);
        builder.Property(i => i.PackageSize).HasPrecision(16, 6);
        builder.Property(i => i.PackageCount).HasPrecision(16, 6);
        builder.Property(i => i.Amount).HasPrecision(12, 2);
        builder.Property(i => i.BaseQuantity).HasPrecision(16, 6);
        builder.Property(i => i.UnitCost).HasPrecision(18, 6);
        builder.Property(i => i.PackagePrice).HasPrecision(18, 6);
        builder.HasOne(i => i.Ingredient).WithMany().HasForeignKey(i => i.IngredientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(i => i.Unit).WithMany().HasForeignKey(i => i.UnitId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Package>().WithMany().HasForeignKey(i => i.PackageId).OnDelete(DeleteBehavior.Restrict);
    }
}
