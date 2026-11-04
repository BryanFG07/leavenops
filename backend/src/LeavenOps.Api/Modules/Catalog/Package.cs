using LeavenOps.Api.Shared.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LeavenOps.Api.Modules.Catalog;

// A frequent presentation of an ingredient ("Costal 25 kg Selecta"), used as a capture shortcut.
// Purchases copy its values, so editing a package never changes past purchases.
public class Package : IHasTimestamps
{
    public const int NameMaxLength = 60;
    public const int BrandMaxLength = 60;

    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid IngredientId { get; set; }
    public Ingredient Ingredient { get; set; } = null!;
    public required string Name { get; set; }
    public string? Brand { get; set; }
    public decimal Size { get; set; }
    public Guid UnitId { get; set; }
    public Unit Unit { get; set; } = null!;

    // Bulk products ("a granel"): the captured count is the weight or volume, not a number of packages.
    public bool IsBulk { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class PackageConfiguration : IEntityTypeConfiguration<Package>
{
    public void Configure(EntityTypeBuilder<Package> builder)
    {
        builder.ToTable("packages", t => t.HasCheckConstraint("ck_packages_size", "size > 0"));
        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.Property(p => p.Name).HasMaxLength(Package.NameMaxLength);
        builder.Property(p => p.Brand).HasMaxLength(Package.BrandMaxLength);
        builder.Property(p => p.Size).HasPrecision(16, 6);
        builder.HasOne(p => p.Ingredient).WithMany().HasForeignKey(p => p.IngredientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(p => p.Unit).WithMany().HasForeignKey(p => p.UnitId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(p => p.IngredientId);
    }
}
