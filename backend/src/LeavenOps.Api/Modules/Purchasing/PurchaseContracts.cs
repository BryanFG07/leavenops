namespace LeavenOps.Api.Modules.Purchasing;

public record PurchaseLineRequest(
    Guid? IngredientId,
    Guid? PackageId,
    string? PackageName,
    string? Brand,
    decimal? PackageSize,
    Guid? UnitId,
    bool? IsBulk,
    decimal? PackageCount,
    decimal? Amount);

// Totals sent by the browser are ignored on purpose: the backend always recalculates.
public record RecordPurchaseRequest(
    Guid? IdempotencyKey,
    DateOnly? PurchasedOn,
    Guid? SupplierId,
    string? PaymentMethod,
    string? Notes,
    List<PurchaseLineRequest>? Items,
    bool? AcknowledgeWarnings = null,
    decimal? Total = null);

public record UpdatePurchaseRequest(string? PaymentMethod, string? Notes);

public record CancelPurchaseRequest(string? Reason);

public record PurchaseItemResponse(
    Guid Id,
    int LineNumber,
    Guid IngredientId,
    string IngredientName,
    string BaseUnitCode,
    Guid? PackageId,
    string? Brand,
    string PackageName,
    decimal PackageSize,
    Guid UnitId,
    string UnitCode,
    bool IsBulk,
    decimal PackageCount,
    decimal Amount,
    decimal BaseQuantity,
    decimal UnitCost,
    decimal PackagePrice);

public record PurchaseResponse(
    Guid Id,
    int Number,
    string Folio,
    DateOnly PurchasedOn,
    Guid SupplierId,
    string SupplierName,
    string PaymentMethod,
    decimal Total,
    string Status,
    string? Notes,
    DateTime CreatedAt,
    string CreatedByName,
    DateTime? CancelledAt,
    string? CancelledByName,
    string? CancelReason,
    List<PurchaseItemResponse> Items)
{
    public static PurchaseResponse From(Purchase p) => new(
        p.Id, p.Number, p.Folio, p.PurchasedOn, p.SupplierId, p.Supplier.Name, p.PaymentMethod, p.Total, p.Status,
        p.Notes, p.CreatedAt, p.CreatedBy.Name, p.CancelledAt, p.CancelledBy?.Name, p.CancelReason,
        p.Items.OrderBy(i => i.LineNumber).Select(i => new PurchaseItemResponse(
            i.Id, i.LineNumber, i.IngredientId, i.Ingredient.Name, i.Ingredient.BaseUnit.Code, i.PackageId, i.Brand,
            i.PackageName, i.PackageSize, i.UnitId, i.Unit.Code, i.IsBulk, i.PackageCount, i.Amount, i.BaseQuantity,
            i.UnitCost, i.PackagePrice)).ToList());
}

public record PurchaseSummaryResponse(
    Guid Id,
    int Number,
    string Folio,
    DateOnly PurchasedOn,
    Guid SupplierId,
    string SupplierName,
    string PaymentMethod,
    decimal Total,
    string Status,
    int ItemCount);

// PeriodTotal sums only confirmed purchases matching the filters (all pages).
public record PurchaseListResponse(
    List<PurchaseSummaryResponse> Items,
    int Page,
    int PageSize,
    int TotalCount,
    decimal PeriodTotal);

public record PreviewLineResponse(int LineNumber, decimal Amount, decimal BaseQuantity, decimal UnitCost, decimal PackagePrice);

public record PurchaseWarning(
    string Code,
    int? LineNumber = null,
    Guid? IngredientId = null,
    decimal? PreviousUnitCost = null,
    decimal? UnitCost = null,
    Guid? PurchaseId = null,
    string? Folio = null);

public record PreviewResponse(decimal Total, List<PreviewLineResponse> Items, List<PurchaseWarning> Warnings);
