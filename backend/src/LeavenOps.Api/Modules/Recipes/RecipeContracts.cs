namespace LeavenOps.Api.Modules.Recipes;

public record RecipeItemRequest(Guid? IngredientId, decimal? Quantity, Guid? UnitId);

public record SaveRecipeRequest(int? YieldPieces, string? Notes, List<RecipeItemRequest>? Items);

public record RecipeItemResponse(
    Guid IngredientId,
    string IngredientName,
    decimal Quantity,
    Guid UnitId,
    string UnitCode,
    decimal BaseQuantity,
    string BaseUnitCode,
    decimal? AverageCost,
    decimal? Cost,
    bool IsStockable);

public record RecipeResponse(
    Guid Id,
    Guid ProductId,
    string ProductName,
    int Version,
    int YieldPieces,
    string? Notes,
    bool IsCurrent,
    bool IsUsed,
    DateTime CreatedAt,
    string CreatedByName,
    decimal Price,
    decimal? WholesalePrice,
    decimal BatchCost,
    decimal PieceCost,
    bool IsComplete,
    decimal? Margin,
    decimal? WholesaleMargin,
    List<RecipeItemResponse> Items);

public record RecipeVersionResponse(Guid Id, int Version, int YieldPieces, int ItemCount, bool IsCurrent, DateTime CreatedAt,
    DateTime? RetiredAt, string CreatedByName);

// Cost and margin per product with a current recipe, for the products list.
public record RecipeCostResponse(Guid ProductId, int Version, int YieldPieces, decimal PieceCost, bool IsComplete,
    decimal? Margin, decimal? WholesaleMargin);
