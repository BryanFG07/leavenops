using LeavenOps.Api.Modules.Auth;
using LeavenOps.Api.Modules.Catalog;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LeavenOps.Api.Modules.Inventory;

// Append-only ledger. Stock of an ingredient = sum of its movement quantities (base unit).
// A mistake is never edited or deleted: it is undone with a reversal movement pointing to it.
public class InventoryMovement
{
    public const int ReasonMaxLength = 300;

    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid IngredientId { get; init; }
    public Ingredient Ingredient { get; init; } = null!;
    public DateOnly OccurredOn { get; init; }
    public required string Type { get; init; }
    public decimal Quantity { get; init; }
    public decimal UnitCost { get; init; }
    public decimal TotalCost { get; init; }
    public required string SourceType { get; init; }
    public Guid? SourceId { get; init; }
    public Guid? ReversesId { get; init; }
    public string? Reason { get; init; }
    public Guid CreatedById { get; init; }
    public User CreatedBy { get; init; } = null!;
    public DateTime CreatedAt { get; init; }
}

public static class MovementType
{
    public const string Opening = "opening";
    public const string Purchase = "purchase";
    public const string CountConsumption = "count_consumption";
    public const string CountSurplus = "count_surplus";
    public const string Waste = "waste";
    public const string Adjustment = "adjustment";
    public const string Reversal = "reversal";
    // Ingredients of a recipe taken out when its product is produced (E6).
    public const string Production = "production";

    public static readonly IReadOnlyList<string> All =
        [Opening, Purchase, CountConsumption, CountSurplus, Waste, Adjustment, Reversal, Production];

    // Movements that bring their own cost and therefore move the weighted average.
    public static bool CarriesCost(string type) => type is Opening or Purchase or Reversal;
}

public static class MovementSource
{
    public const string PurchaseItem = "purchase_item";
    public const string StockCountItem = "stock_count_item";
    public const string Manual = "manual";
    public const string ProductMovement = "product_movement";
}

public class InventoryMovementConfiguration : IEntityTypeConfiguration<InventoryMovement>
{
    public void Configure(EntityTypeBuilder<InventoryMovement> builder)
    {
        builder.ToTable("inventory_movements", t =>
        {
            t.HasCheckConstraint("ck_inventory_movements_type",
                "type IN ('opening', 'purchase', 'count_consumption', 'count_surplus', 'waste', 'adjustment', 'reversal', 'production')");
            t.HasCheckConstraint("ck_inventory_movements_source",
                "source_type IN ('purchase_item', 'stock_count_item', 'manual', 'product_movement')");
            t.HasCheckConstraint("ck_inventory_movements_quantity", "quantity <> 0");
            t.HasCheckConstraint("ck_inventory_movements_unit_cost", "unit_cost >= 0");
            t.HasCheckConstraint("ck_inventory_movements_reversal", "(type = 'reversal') = (reverses_id IS NOT NULL)");
        });
        builder.Property(m => m.Id).ValueGeneratedNever();
        builder.Property(m => m.Type).HasMaxLength(30);
        builder.Property(m => m.SourceType).HasMaxLength(30);
        builder.Property(m => m.Quantity).HasPrecision(16, 6);
        builder.Property(m => m.UnitCost).HasPrecision(18, 6);
        builder.Property(m => m.TotalCost).HasPrecision(14, 2);
        builder.Property(m => m.Reason).HasMaxLength(InventoryMovement.ReasonMaxLength);
        builder.HasIndex(m => new { m.IngredientId, m.CreatedAt });
        // One operation never moves an ingredient twice (a retried purchase or count). A purchase or count line
        // has a single ingredient; a production takes several, one movement each.
        builder.HasIndex(m => new { m.SourceType, m.SourceId, m.Type, m.IngredientId }).IsUnique().HasFilter("source_id IS NOT NULL")
            .HasDatabaseName("ix_inventory_movements_source");
        // A movement is reversed at most once.
        builder.HasIndex(m => m.ReversesId).IsUnique().HasFilter("reverses_id IS NOT NULL");
        builder.HasOne(m => m.Ingredient).WithMany().HasForeignKey(m => m.IngredientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(m => m.CreatedBy).WithMany().HasForeignKey(m => m.CreatedById).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<InventoryMovement>().WithMany().HasForeignKey(m => m.ReversesId).OnDelete(DeleteBehavior.Restrict);
    }
}
