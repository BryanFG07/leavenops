using LeavenOps.Api.Modules.Auth;
using LeavenOps.Api.Modules.Catalog;
using LeavenOps.Api.Modules.Sales;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LeavenOps.Api.Modules.Recipes;

// One version of a product's recipe, per batch: the ingredients of a batch and the pieces it yields. A recipe
// captured "per piece" is a batch that yields 1. The current version is the one not retired (at most one per
// product). A version used by a production is never edited: saving it again creates the next version.
public class Recipe
{
    public const int NotesMaxLength = 500;
    public const int MaxYield = 10_000;
    public const int MaxItems = 50;

    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid ProductId { get; init; }
    public Product Product { get; init; } = null!;
    public int Version { get; init; }
    public int YieldPieces { get; set; }
    public string? Notes { get; set; }
    public DateTime? RetiredAt { get; set; }
    public Guid CreatedById { get; set; }
    public User CreatedBy { get; set; } = null!;
    public DateTime CreatedAt { get; set; }
    public List<RecipeItem> Items { get; set; } = [];
}

public class RecipeItem
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid RecipeId { get; init; }
    public int LineNumber { get; init; }
    public Guid IngredientId { get; init; }
    public Ingredient Ingredient { get; init; } = null!;

    // As captured (450 g), and converted to the ingredient's base unit (0.45 kg).
    public decimal Quantity { get; init; }
    public Guid UnitId { get; init; }
    public Unit Unit { get; init; } = null!;
    public decimal BaseQuantity { get; init; }
}

public class RecipeConfiguration : IEntityTypeConfiguration<Recipe>
{
    public void Configure(EntityTypeBuilder<Recipe> builder)
    {
        builder.ToTable("recipes", t =>
        {
            t.HasCheckConstraint("ck_recipes_version", "version >= 1");
            t.HasCheckConstraint("ck_recipes_yield", "yield_pieces >= 1");
        });
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.Notes).HasMaxLength(Recipe.NotesMaxLength);
        builder.HasIndex(r => new { r.ProductId, r.Version }).IsUnique();
        // At most one current version per product.
        builder.HasIndex(r => r.ProductId).IsUnique().HasFilter("retired_at IS NULL").HasDatabaseName("ix_recipes_current");
        builder.HasOne(r => r.Product).WithMany().HasForeignKey(r => r.ProductId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(r => r.CreatedBy).WithMany().HasForeignKey(r => r.CreatedById).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(r => r.Items).WithOne().HasForeignKey(i => i.RecipeId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class RecipeItemConfiguration : IEntityTypeConfiguration<RecipeItem>
{
    public void Configure(EntityTypeBuilder<RecipeItem> builder)
    {
        builder.ToTable("recipe_items", t =>
        {
            t.HasCheckConstraint("ck_recipe_items_quantity", "quantity > 0");
            t.HasCheckConstraint("ck_recipe_items_base_quantity", "base_quantity > 0");
        });
        builder.Property(i => i.Id).ValueGeneratedNever();
        builder.Property(i => i.Quantity).HasPrecision(16, 6);
        builder.Property(i => i.BaseQuantity).HasPrecision(16, 6);
        builder.HasIndex(i => new { i.RecipeId, i.LineNumber }).IsUnique();
        builder.HasIndex(i => new { i.RecipeId, i.IngredientId }).IsUnique();
        builder.HasOne(i => i.Ingredient).WithMany().HasForeignKey(i => i.IngredientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(i => i.Unit).WithMany().HasForeignKey(i => i.UnitId).OnDelete(DeleteBehavior.Restrict);
    }
}
