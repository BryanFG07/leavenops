using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LeavenOps.Api.Modules.Catalog;

// Fixed list seeded by migration. Conversion only happens within one dimension:
// g <-> kg yes, kg <-> L never.
public class Unit
{
    public Guid Id { get; init; }
    public required string Code { get; init; }
    public required string Name { get; init; }
    public required string Dimension { get; init; }
    public decimal FactorToBase { get; init; }

    public bool IsBase => FactorToBase == 1m;
}

public static class UnitDimension
{
    public const string Mass = "mass";
    public const string Volume = "volume";
    public const string Count = "count";
}

public static class Units
{
    public static readonly Unit Kilogram = new() { Id = Guid.Parse("01970000-0000-7000-8000-000000000001"), Code = "kg", Name = "Kilogramo", Dimension = UnitDimension.Mass, FactorToBase = 1m };
    public static readonly Unit Gram = new() { Id = Guid.Parse("01970000-0000-7000-8000-000000000002"), Code = "g", Name = "Gramo", Dimension = UnitDimension.Mass, FactorToBase = 0.001m };
    public static readonly Unit Liter = new() { Id = Guid.Parse("01970000-0000-7000-8000-000000000003"), Code = "l", Name = "Litro", Dimension = UnitDimension.Volume, FactorToBase = 1m };
    public static readonly Unit Milliliter = new() { Id = Guid.Parse("01970000-0000-7000-8000-000000000004"), Code = "ml", Name = "Mililitro", Dimension = UnitDimension.Volume, FactorToBase = 0.001m };
    public static readonly Unit Piece = new() { Id = Guid.Parse("01970000-0000-7000-8000-000000000005"), Code = "pc", Name = "Pieza", Dimension = UnitDimension.Count, FactorToBase = 1m };

    public static readonly IReadOnlyList<Unit> All = [Kilogram, Gram, Liter, Milliliter, Piece];
}

public class UnitConfiguration : IEntityTypeConfiguration<Unit>
{
    public void Configure(EntityTypeBuilder<Unit> builder)
    {
        builder.ToTable("units", t =>
            t.HasCheckConstraint("ck_units_dimension", "dimension IN ('mass', 'volume', 'count')"));
        builder.Property(u => u.Id).ValueGeneratedNever();
        builder.Property(u => u.Code).HasMaxLength(10);
        builder.Property(u => u.Name).HasMaxLength(50);
        builder.Property(u => u.Dimension).HasMaxLength(10);
        builder.Property(u => u.FactorToBase).HasPrecision(18, 6);
        builder.Ignore(u => u.IsBase);
        builder.HasIndex(u => u.Code).IsUnique();

        builder.HasData(Units.All.Select(u => new
        {
            u.Id,
            u.Code,
            u.Name,
            u.Dimension,
            u.FactorToBase,
        }));
    }
}
