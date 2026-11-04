using LeavenOps.Api.Modules.Auth;
using LeavenOps.Api.Modules.Catalog;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LeavenOps.Api.Modules.Inventory;

// A physical count, saved already confirmed. The opening count happens once and starts the stock;
// periodic counts record the consumption (or surplus) found by difference.
public class StockCount
{
    public const int NotesMaxLength = 500;

    public Guid Id { get; init; } = Guid.CreateVersion7();
    public DateOnly CountedOn { get; init; }
    public required string Type { get; init; }
    public string? Notes { get; init; }
    public Guid IdempotencyKey { get; init; }
    public Guid CreatedById { get; init; }
    public User CreatedBy { get; init; } = null!;
    public DateTime CreatedAt { get; init; }
    public List<StockCountItem> Items { get; init; } = [];
}

public class StockCountItem
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid StockCountId { get; init; }
    public Guid IngredientId { get; init; }
    public Ingredient Ingredient { get; init; } = null!;
    public decimal ExpectedQuantity { get; init; }
    public decimal CountedQuantity { get; init; }
    public decimal Difference { get; init; }
    public decimal UnitCost { get; init; }
}

public static class StockCountType
{
    public const string Opening = "opening";
    public const string Periodic = "periodic";

    public static bool IsValid(string? type) => type is Opening or Periodic;
}

public class StockCountConfiguration : IEntityTypeConfiguration<StockCount>
{
    public void Configure(EntityTypeBuilder<StockCount> builder)
    {
        builder.ToTable("stock_counts", t => t.HasCheckConstraint("ck_stock_counts_type", "type IN ('opening', 'periodic')"));
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.Type).HasMaxLength(20);
        builder.Property(c => c.Notes).HasMaxLength(StockCount.NotesMaxLength);
        builder.HasIndex(c => c.IdempotencyKey).IsUnique();
        // There is exactly one opening count.
        builder.HasIndex(c => c.Type).IsUnique().HasFilter("type = 'opening'").HasDatabaseName("ix_stock_counts_single_opening");
        builder.HasOne(c => c.CreatedBy).WithMany().HasForeignKey(c => c.CreatedById).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(c => c.Items).WithOne().HasForeignKey(i => i.StockCountId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class StockCountItemConfiguration : IEntityTypeConfiguration<StockCountItem>
{
    public void Configure(EntityTypeBuilder<StockCountItem> builder)
    {
        builder.ToTable("stock_count_items", t => t.HasCheckConstraint("ck_stock_count_items_counted", "counted_quantity >= 0"));
        builder.Property(i => i.Id).ValueGeneratedNever();
        builder.Property(i => i.ExpectedQuantity).HasPrecision(16, 6);
        builder.Property(i => i.CountedQuantity).HasPrecision(16, 6);
        builder.Property(i => i.Difference).HasPrecision(16, 6);
        builder.Property(i => i.UnitCost).HasPrecision(18, 6);
        builder.HasIndex(i => new { i.StockCountId, i.IngredientId }).IsUnique();
        builder.HasOne(i => i.Ingredient).WithMany().HasForeignKey(i => i.IngredientId).OnDelete(DeleteBehavior.Restrict);
    }
}
