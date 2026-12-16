namespace LeavenOps.Api.Modules.Sales;

public record CategoryRequest(string? Name, int? SortOrder);

public record CategoryResponse(Guid Id, string Name, int SortOrder, bool IsActive)
{
    public static CategoryResponse From(ProductCategory c) => new(c.Id, c.Name, c.SortOrder, c.IsActive);
}

public record CreateProductRequest(string? Name, Guid? CategoryId, decimal? Price, decimal? WholesalePrice, int? SortOrder);

public record UpdateProductRequest(string? Name, Guid? CategoryId, int? SortOrder);

// Sets the regular (retail) or the wholesale price. A null wholesale price removes it.
public record SetPriceRequest(string? Type, decimal? Price);

public record ProductResponse(
    Guid Id,
    string Name,
    Guid CategoryId,
    string CategoryName,
    decimal Price,
    decimal? WholesalePrice,
    int SortOrder,
    bool IsActive,
    bool TracksStock,
    int CurrentStock)
{
    public static ProductResponse From(Product p) =>
        new(p.Id, p.Name, p.CategoryId, p.Category.Name, p.CurrentPrice, p.WholesalePrice, p.SortOrder, p.IsActive,
            p.TracksStock, p.CurrentStock);
}

public record StockTrackingRequest(bool? TracksStock);

public record PriceHistoryEntry(string Type, decimal? Price, DateTime EffectiveFrom, string ChangedByName);

public record CategoryPriceResponse(int UpdatedProducts);
