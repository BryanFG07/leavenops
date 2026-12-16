namespace LeavenOps.Api.Modules.Production;

public record ProductionLineRequest(Guid? ProductId, int? Quantity);

public record RecordProductionRequest(Guid? IdempotencyKey, List<ProductionLineRequest>? Items);

public record RecordWasteRequest(Guid? IdempotencyKey, Guid? ProductId, int? Quantity, string? Reason, string? Notes);

public record ReverseProductMovementRequest(string? Notes);

public record ProductMovementResponse(
    Guid Id,
    Guid ProductId,
    string ProductName,
    DateOnly BusinessDate,
    string Type,
    int Quantity,
    string? WasteReason,
    string? Notes,
    decimal? UnitPrice,
    Guid? SaleId,
    Guid? ReversesId,
    bool IsReversed,
    Guid CreatedById,
    string CreatedByName,
    DateTime CreatedAt);

// One row per product that tracks stock: what happened on the day and what was left at its end.
public record ProductStockResponse(
    Guid ProductId,
    string Name,
    string CategoryName,
    bool IsActive,
    decimal Price,
    int Produced,
    int Sold,
    int Waste,
    int Available);

public record ProductStockDayResponse(DateOnly Date, List<ProductStockResponse> Items);

public record ProductStockMismatch(Guid ProductId, string Name, int StoredStock, int MovementsStock);

public record ProductStockVerifyResponse(bool Ok, List<ProductStockMismatch> Mismatches);
