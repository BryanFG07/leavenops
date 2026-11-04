using LeavenOps.Api.Shared.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LeavenOps.Api.Modules.Catalog;

public class Ingredient : IHasTimestamps
{
    public const int NameMaxLength = 100;
    public const int NotesMaxLength = 500;

    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required string Name { get; set; }
    public required string NameKey { get; set; }
    public required string Category { get; set; }
    public Guid BaseUnitId { get; set; }
    public Unit BaseUnit { get; set; } = null!;
    public bool IsStockable { get; set; } = true;
    public decimal? MinStock { get; set; }

    // Derived from the most recent confirmed purchase; never edited by hand.
    public decimal? LastUnitCost { get; set; }
    public DateOnly? LastPurchasedOn { get; set; }

    // Derived from inventory movements (E2) and updated in the same transaction as each movement.
    public decimal CurrentStock { get; set; }
    public decimal? AverageCost { get; set; }

    public string? Notes { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public static class IngredientCategory
{
    public const string Ingredient = "ingredient";
    public const string Filling = "filling";
    public const string Topping = "topping";
    public const string Packaging = "packaging";
    public const string Coffee = "coffee";
    public const string Other = "other";

    public static readonly IReadOnlyList<string> All = [Ingredient, Filling, Topping, Packaging, Coffee, Other];

    public static bool IsValid(string? category) => category is not null && All.Contains(category);
}

public class IngredientConfiguration : IEntityTypeConfiguration<Ingredient>
{
    public void Configure(EntityTypeBuilder<Ingredient> builder)
    {
        builder.ToTable("ingredients", t =>
        {
            t.HasCheckConstraint("ck_ingredients_category",
                "category IN ('ingredient', 'filling', 'topping', 'packaging', 'coffee', 'other')");
            t.HasCheckConstraint("ck_ingredients_min_stock", "min_stock IS NULL OR min_stock >= 0");
        });
        builder.Property(i => i.Id).ValueGeneratedNever();
        builder.Property(i => i.Name).HasMaxLength(Ingredient.NameMaxLength);
        builder.Property(i => i.NameKey).HasMaxLength(Ingredient.NameMaxLength);
        builder.Property(i => i.Category).HasMaxLength(20);
        builder.Property(i => i.MinStock).HasPrecision(16, 6);
        builder.Property(i => i.LastUnitCost).HasPrecision(18, 6);
        builder.Property(i => i.CurrentStock).HasPrecision(16, 6);
        builder.Property(i => i.AverageCost).HasPrecision(18, 6);
        builder.Property(i => i.Notes).HasMaxLength(Ingredient.NotesMaxLength);
        builder.HasIndex(i => i.NameKey).IsUnique();
        builder.HasOne(i => i.BaseUnit).WithMany().HasForeignKey(i => i.BaseUnitId).OnDelete(DeleteBehavior.Restrict);
    }
}
