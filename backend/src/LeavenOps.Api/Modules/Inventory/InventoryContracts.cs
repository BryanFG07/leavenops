namespace LeavenOps.Api.Modules.Inventory;

public record CountLineRequest(Guid? IngredientId, decimal? CountedQuantity);

public record RecordCountRequest(Guid? IdempotencyKey, string? Type, DateOnly? CountedOn, string? Notes, List<CountLineRequest>? Items);

public record ManualMovementRequest(Guid? IngredientId, string? Type, decimal? Quantity, string? Reason, DateOnly? OccurredOn);

public record ReverseMovementRequest(string? Reason);

public record StockItemResponse(
    Guid IngredientId,
    string Name,
    string Category,
    string BaseUnitCode,
    bool IsActive,
    decimal CurrentStock,
    decimal? AverageCost,
    decimal StockValue,
    decimal? MinStock,
    bool BelowMinimum,
    bool NeedsReview,
    bool HasCost);

public record InventoryResponse(bool HasOpeningCount, DateOnly? OpeningCountedOn, decimal TotalValue, List<StockItemResponse> Items);

public record MovementResponse(
    Guid Id,
    DateOnly OccurredOn,
    string Type,
    decimal Quantity,
    decimal UnitCost,
    decimal TotalCost,
    string SourceType,
    Guid? SourceId,
    string? Reference,
    Guid? ReversesId,
    bool IsReversed,
    string? Reason,
    string CreatedByName,
    DateTime CreatedAt);

public record StockCountSummaryResponse(Guid Id, DateOnly CountedOn, string Type, int ItemCount, string CreatedByName, DateTime CreatedAt);

public record StockCountItemResponse(
    Guid IngredientId,
    string IngredientName,
    string BaseUnitCode,
    decimal ExpectedQuantity,
    decimal CountedQuantity,
    decimal Difference,
    decimal UnitCost);

public record StockCountResponse(
    Guid Id,
    DateOnly CountedOn,
    string Type,
    string? Notes,
    string CreatedByName,
    DateTime CreatedAt,
    List<StockCountItemResponse> Items);

public record StockMismatch(Guid IngredientId, string Name, decimal StoredStock, decimal MovementsStock);

public record VerifyResponse(bool Ok, List<StockMismatch> Mismatches);
