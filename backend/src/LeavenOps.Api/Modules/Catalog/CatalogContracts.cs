namespace LeavenOps.Api.Modules.Catalog;

public record UnitResponse(Guid Id, string Code, string Name, string Dimension, decimal FactorToBase)
{
    public static UnitResponse From(Unit u) => new(u.Id, u.Code, u.Name, u.Dimension, u.FactorToBase);
}

public record SetActiveRequest(bool? IsActive);

public record IngredientRequest(
    string? Name,
    string? Category,
    Guid? BaseUnitId,
    bool? IsStockable,
    decimal? MinStock,
    string? Notes);

public record IngredientResponse(
    Guid Id,
    string Name,
    string Category,
    Guid BaseUnitId,
    string BaseUnitCode,
    bool IsStockable,
    decimal? MinStock,
    decimal? LastUnitCost,
    DateOnly? LastPurchasedOn,
    string? Notes,
    bool IsActive)
{
    public static IngredientResponse From(Ingredient i) => new(
        i.Id, i.Name, i.Category, i.BaseUnitId, i.BaseUnit.Code, i.IsStockable, i.MinStock,
        i.LastUnitCost, i.LastPurchasedOn, i.Notes, i.IsActive);
}

public record SupplierRequest(string? Name, string? Phone, string? Notes);

public record SupplierResponse(Guid Id, string Name, string? Phone, string? Notes, bool IsActive)
{
    public static SupplierResponse From(Supplier s) => new(s.Id, s.Name, s.Phone, s.Notes, s.IsActive);
}

public record PackageRequest(Guid? IngredientId, string? Name, string? Brand, decimal? Size, Guid? UnitId, bool? IsBulk);

public record PackageResponse(
    Guid Id,
    Guid IngredientId,
    string Name,
    string? Brand,
    decimal Size,
    Guid UnitId,
    string UnitCode,
    bool IsBulk,
    bool IsActive)
{
    public static PackageResponse From(Package p) =>
        new(p.Id, p.IngredientId, p.Name, p.Brand, p.Size, p.UnitId, p.Unit.Code, p.IsBulk, p.IsActive);
}
