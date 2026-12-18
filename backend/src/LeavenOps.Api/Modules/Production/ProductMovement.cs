using LeavenOps.Api.Modules.Auth;
using LeavenOps.Api.Modules.Sales;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LeavenOps.Api.Modules.Production;

// Append-only ledger of finished bread, in pieces. Available stock of a product = sum of its movements.
// A production or waste entered by mistake is undone with a reversal pointing to it; a sale is undone
// by cancelling it, which returns the pieces it took.
public class ProductMovement
{
    public const int NotesMaxLength = 300;

    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid ProductId { get; init; }
    public Product Product { get; init; } = null!;
    public DateOnly BusinessDate { get; init; }
    public required string Type { get; init; }
    public int Quantity { get; init; }
    public string? WasteReason { get; init; }
    public string? Notes { get; init; }

    // Sale price in effect when waste was recorded: a historical reference, since bread has no cost yet.
    public decimal? UnitPrice { get; init; }
    public Guid? SaleId { get; init; }
    public Guid? ReversesId { get; init; }
    public Guid? IdempotencyKey { get; init; }

    // Productions of a product with a recipe (E6): the version used and the cost of the ingredients it
    // took, valued when it was recorded.
    public Guid? RecipeId { get; init; }
    public decimal? IngredientsCost { get; init; }

    public Guid CreatedById { get; init; }
    public User CreatedBy { get; init; } = null!;
    public DateTime CreatedAt { get; init; }
}

public static class ProductMovementType
{
    public const string Production = "production";
    public const string Sale = "sale";
    public const string SaleCancel = "sale_cancel";
    public const string Waste = "waste";
    public const string Reversal = "reversal";

    public static bool IsReversible(string type) => type is Production or Waste;
}

public static class WasteReason
{
    public const string Stale = "stale";
    public const string Burnt = "burnt";
    public const string Gift = "gift";
    public const string Staff = "staff";
    public const string Other = "other";

    public static bool IsValid(string? reason) => reason is Stale or Burnt or Gift or Staff or Other;
}

public class ProductMovementConfiguration : IEntityTypeConfiguration<ProductMovement>
{
    public void Configure(EntityTypeBuilder<ProductMovement> builder)
    {
        builder.ToTable("product_movements", t =>
        {
            t.HasCheckConstraint("ck_product_movements_type",
                "type IN ('production', 'sale', 'sale_cancel', 'waste', 'reversal')");
            t.HasCheckConstraint("ck_product_movements_quantity", "quantity <> 0");
            t.HasCheckConstraint("ck_product_movements_waste_reason",
                "(type = 'waste') = (waste_reason IS NOT NULL)");
        });
        builder.Property(m => m.Id).ValueGeneratedNever();
        builder.Property(m => m.Type).HasMaxLength(20);
        builder.Property(m => m.WasteReason).HasMaxLength(20);
        builder.Property(m => m.Notes).HasMaxLength(ProductMovement.NotesMaxLength);
        builder.Property(m => m.UnitPrice).HasPrecision(12, 2);
        builder.Property(m => m.IngredientsCost).HasPrecision(14, 2);
        builder.HasIndex(m => m.RecipeId);
        builder.HasOne<LeavenOps.Api.Modules.Recipes.Recipe>().WithMany().HasForeignKey(m => m.RecipeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(m => new { m.ProductId, m.BusinessDate });
        builder.HasIndex(m => m.BusinessDate);
        builder.HasIndex(m => m.SaleId);
        // A movement is reversed at most once.
        builder.HasIndex(m => m.ReversesId).IsUnique().HasFilter("reverses_id IS NOT NULL");
        // A resent production or waste request does not add pieces twice.
        builder.HasIndex(m => new { m.IdempotencyKey, m.ProductId }).IsUnique()
            .HasFilter("idempotency_key IS NOT NULL").HasDatabaseName("ix_product_movements_idempotency");
        builder.HasOne(m => m.Product).WithMany().HasForeignKey(m => m.ProductId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Sale>().WithMany().HasForeignKey(m => m.SaleId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ProductMovement>().WithMany().HasForeignKey(m => m.ReversesId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(m => m.CreatedBy).WithMany().HasForeignKey(m => m.CreatedById).OnDelete(DeleteBehavior.Restrict);
    }
}
