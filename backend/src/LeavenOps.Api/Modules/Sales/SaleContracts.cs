namespace LeavenOps.Api.Modules.Sales;

public record OpenCashSessionRequest(decimal? OpeningAmount);

// The open register with its running totals. Expected cash and the difference are only
// revealed by the close-out (blind count, P6). CashSales is null for the cashier while the
// register is open, so the expected cash cannot be worked out before counting (D21).
public record CashSessionResponse(
    Guid Id,
    int Number,
    string Folio,
    DateOnly BusinessDate,
    string Status,
    DateTime OpenedAt,
    string OpenedByName,
    decimal OpeningAmount,
    int SalesCount,
    decimal? CashSales,
    decimal TransferSales,
    decimal Withdrawals,
    decimal Deposits,
    DateTime? ClosedAt,
    string? ClosedByName,
    decimal? ExpectedCash,
    decimal? CountedCash,
    decimal? Difference,
    string? Notes);

public record SaleLineRequest(Guid? ProductId, int? Quantity);

public record SalePaymentRequest(string? Method, decimal? Amount, decimal? Received, string? Reference);

public record RecordSaleRequest(
    Guid? IdempotencyKey,
    bool? IsWholesale,
    List<SaleLineRequest>? Items,
    decimal? Discount,
    string? DiscountReason,
    List<SalePaymentRequest>? Payments);

public record SaleItemResponse(int LineNumber, Guid ProductId, string ProductName, string PriceType, decimal UnitPrice, int Quantity, decimal Amount);

public record SalePaymentResponse(string Method, decimal Amount, decimal? Received, decimal? Change, string? Reference);

public record SaleResponse(
    Guid Id,
    int Number,
    string Folio,
    Guid CashSessionId,
    DateTime SoldAt,
    DateOnly BusinessDate,
    bool IsWholesale,
    decimal Subtotal,
    decimal Discount,
    string? DiscountReason,
    decimal Total,
    string Status,
    string CreatedByName,
    DateTime? CancelledAt,
    string? CancelledByName,
    string? CancelReason,
    List<SaleItemResponse> Items,
    List<SalePaymentResponse> Payments)
{
    public static SaleResponse From(Sale s) => new(
        s.Id, s.Number, s.Folio, s.CashSessionId, s.SoldAt, s.BusinessDate, s.IsWholesale, s.Subtotal, s.Discount,
        s.DiscountReason, s.Total, s.Status, s.CreatedBy.Name, s.CancelledAt, s.CancelledBy?.Name, s.CancelReason,
        s.Items.OrderBy(i => i.LineNumber)
            .Select(i => new SaleItemResponse(i.LineNumber, i.ProductId, i.ProductName, i.PriceType, i.UnitPrice, i.Quantity, i.Amount))
            .ToList(),
        s.Payments.OrderBy(p => p.Method)
            .Select(p => new SalePaymentResponse(p.Method, p.Amount, p.Received, p.Change, p.Reference))
            .ToList());
}

public record SaleSummaryResponse(
    Guid Id,
    string Folio,
    DateTime SoldAt,
    DateOnly BusinessDate,
    bool IsWholesale,
    decimal Total,
    string Status,
    int Pieces,
    List<string> Methods,
    string CreatedByName);

public record CancelSaleRequest(string? Reason);

public record CashMovementRequest(string? Type, decimal? Amount, string? Reason);

// ExpenseId: the confirmed expense recorded for this movement (admin only), so a withdrawal is converted once.
public record CashMovementResponse(Guid Id, string Type, decimal Amount, string Reason, DateTime CreatedAt, string CreatedByName, Guid? ExpenseId = null);

public record CloseCashSessionRequest(decimal? CountedCash, string? Notes);

public record CashSessionNotesRequest(string? Notes);

// A sale cancelled after its register was closed: the closed count is not recalculated (section 5.3).
public record LateCancellationResponse(Guid SaleId, string Folio, decimal Total, decimal CashAmount, DateTime CancelledAt, string CancelledByName, string Reason);

public record CashSessionDetailResponse(CashSessionResponse Session, List<CashMovementResponse> Movements, List<LateCancellationResponse> LateCancellations);

public record SalesReportRow(string Key, string Label, int SalesCount, int Pieces, decimal Amount, decimal RetailAmount, decimal WholesaleAmount);

public record SalesReportResponse(
    DateOnly From,
    DateOnly To,
    string GroupBy,
    int SalesCount,
    decimal Total,
    decimal RetailTotal,
    decimal WholesaleTotal,
    int CancelledCount,
    List<SalesReportRow> Rows);
