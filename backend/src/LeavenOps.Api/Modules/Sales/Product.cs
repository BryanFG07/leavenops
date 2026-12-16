using LeavenOps.Api.Modules.Auth;
using LeavenOps.Api.Shared.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LeavenOps.Api.Modules.Sales;

public class ProductCategory : IHasTimestamps
{
    public const int NameMaxLength = 60;

    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required string Name { get; set; }
    public required string NameKey { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

// Everything is sold by the piece for now (P8), so there is no sale unit.
public class Product : IHasTimestamps
{
    public const int NameMaxLength = 80;

    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required string Name { get; set; }
    public required string NameKey { get; set; }
    public Guid CategoryId { get; set; }
    public ProductCategory Category { get; set; } = null!;

    // Current prices; every change is also kept in product_prices.
    public decimal CurrentPrice { get; set; }
    public decimal? WholesalePrice { get; set; }

    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;

    // Finished bread kept as available stock (E5). current_stock always equals the sum of its
    // product_movements and may be negative when more was sold than recorded (P5).
    public bool TracksStock { get; set; }
    public int CurrentStock { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    // Price charged for one piece: the wholesale price when the sale is marked as wholesale
    // and the product has one; the regular price otherwise.
    public (decimal Price, string Type) PriceFor(bool wholesale) =>
        wholesale && WholesalePrice is not null
            ? (WholesalePrice.Value, PriceType.Wholesale)
            : (CurrentPrice, PriceType.Retail);
}

public static class PriceType
{
    public const string Retail = "retail";
    public const string Wholesale = "wholesale";

    public static bool IsValid(string? type) => type is Retail or Wholesale;
}

// Append-only price history. A null price on a wholesale row means the wholesale price was removed.
public class ProductPrice
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid ProductId { get; init; }
    public required string PriceType { get; init; }
    public decimal? Price { get; init; }
    public DateTime EffectiveFrom { get; init; }
    public Guid CreatedById { get; init; }
    public User CreatedBy { get; init; } = null!;
}

public class ProductCategoryConfiguration : IEntityTypeConfiguration<ProductCategory>
{
    public void Configure(EntityTypeBuilder<ProductCategory> builder)
    {
        builder.ToTable("product_categories");
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.Name).HasMaxLength(ProductCategory.NameMaxLength);
        builder.Property(c => c.NameKey).HasMaxLength(ProductCategory.NameMaxLength);
        builder.HasIndex(c => c.NameKey).IsUnique();
    }
}

public class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.ToTable("products", t =>
        {
            t.HasCheckConstraint("ck_products_current_price", "current_price > 0");
            t.HasCheckConstraint("ck_products_wholesale_price", "wholesale_price IS NULL OR wholesale_price > 0");
        });
        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.Property(p => p.Name).HasMaxLength(Product.NameMaxLength);
        builder.Property(p => p.NameKey).HasMaxLength(Product.NameMaxLength);
        builder.Property(p => p.CurrentPrice).HasPrecision(12, 2);
        builder.Property(p => p.WholesalePrice).HasPrecision(12, 2);
        builder.HasIndex(p => p.NameKey).IsUnique();
        builder.HasOne(p => p.Category).WithMany().HasForeignKey(p => p.CategoryId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class ProductPriceConfiguration : IEntityTypeConfiguration<ProductPrice>
{
    public void Configure(EntityTypeBuilder<ProductPrice> builder)
    {
        builder.ToTable("product_prices", t =>
        {
            t.HasCheckConstraint("ck_product_prices_type", "price_type IN ('retail', 'wholesale')");
            t.HasCheckConstraint("ck_product_prices_price",
                "(price_type = 'retail' AND price > 0) OR (price_type = 'wholesale' AND (price IS NULL OR price > 0))");
        });
        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.Property(p => p.PriceType).HasMaxLength(20);
        builder.Property(p => p.Price).HasPrecision(12, 2);
        builder.HasIndex(p => new { p.ProductId, p.EffectiveFrom });
        builder.HasOne<Product>().WithMany().HasForeignKey(p => p.ProductId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(p => p.CreatedBy).WithMany().HasForeignKey(p => p.CreatedById).OnDelete(DeleteBehavior.Restrict);
    }
}
