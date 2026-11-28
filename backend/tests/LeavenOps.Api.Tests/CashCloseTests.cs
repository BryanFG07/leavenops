using System.Net;
using System.Net.Http.Json;
using LeavenOps.Api.Modules.Sales;
using static LeavenOps.Api.Tests.SalesTestData;
using static LeavenOps.Api.Tests.TestClients;

namespace LeavenOps.Api.Tests;

[Collection(ApiCollection.Name)]
public class CashCloseTests(ApiFactory factory)
{
    private static SalePaymentRequest Cash(decimal amount) => new(SalePaymentMethod.Cash, amount, null, null);

    private static SalePaymentRequest Transfer(decimal amount) => new(SalePaymentMethod.Transfer, amount, null, null);

    private static Task<HttpResponseMessage> CancelAsync(HttpClient client, Guid saleId, string? reason = "Error de captura") =>
        client.PostAsJsonAsync($"/api/sales/{saleId}/cancel", new CancelSaleRequest(reason));

    private static Task<HttpResponseMessage> MoveAsync(HttpClient client, Guid sessionId, string type, decimal amount, string? reason = "Pago de gas") =>
        client.PostAsJsonAsync($"/api/cash-sessions/{sessionId}/movements", new CashMovementRequest(type, amount, reason));

    private static async Task<CashSessionResponse> CloseAsync(HttpClient client, Guid sessionId, decimal counted, string? notes = null)
    {
        var response = await client.PostAsJsonAsync($"/api/cash-sessions/{sessionId}/close", new CloseCashSessionRequest(counted, notes));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<CashSessionResponse>())!;
    }

    [Fact]
    public async Task The_cashier_cancels_a_sale_of_the_open_register_with_a_reason()
    {
        var admin = await factory.LoggedInAdminAsync();
        var cashier = await factory.LoggedInCashierAsync();
        var product = await admin.CreateProductAsync(20m);
        await factory.FreshCashSessionAsync(cashier);
        var sale = await cashier.SellAsync(product);

        var noReason = await CancelAsync(cashier, sale.Id, " ");
        var cancelled = await CancelAsync(cashier, sale.Id, " Se equivocó de pan ");
        var again = await CancelAsync(cashier, sale.Id);
        var body = await cancelled.Content.ReadFromJsonAsync<SaleResponse>();
        var current = await cashier.CurrentCashSessionAsync();

        Assert.Equal(["required"], (await noReason.Content.ReadFromJsonAsync<ValidationBody>())!.Errors["reason"]);
        Assert.Equal((SaleStatus.Cancelled, "Se equivocó de pan", "Cajero"), (body!.Status, body.CancelReason, body.CancelledByName));
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Equal("already_cancelled", (await again.Content.ReadFromJsonAsync<ErrorBody>())!.Error);
        Assert.Equal(0, current!.SalesCount);
    }

    [Fact]
    public async Task The_close_out_counts_cash_sales_and_movements_and_stores_the_difference()
    {
        var admin = await factory.LoggedInAdminAsync();
        var cashier = await factory.LoggedInCashierAsync();
        var product = await admin.CreateProductAsync(50m);
        var session = await factory.FreshCashSessionAsync(cashier, 300m);
        await cashier.RecordSaleAsync(Sale([(product.Id, 2)], null, [Cash(100m)]));
        await cashier.RecordSaleAsync(Sale([(product.Id, 2)], null, [Cash(30m), Transfer(70m)]));
        var toCancel = await cashier.SellAsync(product);
        await CancelAsync(cashier, toCancel.Id);
        (await MoveAsync(cashier, session.Id, CashMovementType.Withdrawal, 80m)).EnsureSuccessStatusCode();
        (await MoveAsync(cashier, session.Id, CashMovementType.Deposit, 20m, "Cambio del banco")).EnsureSuccessStatusCode();

        var open = await admin.CurrentCashSessionAsync();
        var openForCashier = await cashier.CurrentCashSessionAsync();
        var closed = await CloseAsync(cashier, session.Id, 365.5m, "  ");
        var afterClose = await cashier.PostAsJsonAsync("/api/sales", Sale([(product.Id, 1)], null, [Cash(50m)]));
        var closeAgain = await cashier.PostAsJsonAsync($"/api/cash-sessions/{session.Id}/close", new CloseCashSessionRequest(1m, null));
        var moveAfter = await MoveAsync(cashier, session.Id, CashMovementType.Deposit, 1m);

        // 300 + 100 + 30 − 80 + 20 = 370; the transfer and the cancelled sale do not count.
        Assert.Null(open!.ExpectedCash);
        // Blind count (D21): the cashier gets no cash sales, so cannot work out the expected cash.
        Assert.Equal(((decimal?)null, 70m, 80m, 20m, 300m),
            (openForCashier!.CashSales, openForCashier.TransferSales, openForCashier.Withdrawals, openForCashier.Deposits, openForCashier.OpeningAmount));
        Assert.Null(openForCashier.ExpectedCash);
        Assert.Equal((130m, 70m, 80m, 20m), (open.CashSales, open.TransferSales, open.Withdrawals, open.Deposits));
        Assert.Equal((decimal?)130m, closed.CashSales);
        Assert.Equal((CashSessionStatus.Closed, (decimal?)370m, (decimal?)365.5m, (decimal?)-4.5m, (string?)null, "Cajero"),
            (closed.Status, closed.ExpectedCash, closed.CountedCash, closed.Difference, closed.Notes, closed.ClosedByName));
        Assert.Equal("no_open_cash_session", (await afterClose.Content.ReadFromJsonAsync<ErrorBody>())!.Error);
        Assert.Equal("cash_session_closed", (await closeAgain.Content.ReadFromJsonAsync<ErrorBody>())!.Error);
        Assert.Equal("cash_session_closed", (await moveAfter.Content.ReadFromJsonAsync<ErrorBody>())!.Error);
    }

    [Fact]
    public async Task The_cashier_explains_a_difference_after_the_blind_count()
    {
        var cashier = await factory.LoggedInCashierAsync();
        var session = await factory.FreshCashSessionAsync(cashier, 100m);
        await CloseAsync(cashier, session.Id, 90m);

        var response = await cashier.PatchAsJsonAsync($"/api/cash-sessions/{session.Id}/notes", new CashSessionNotesRequest(" Faltó un billete "));
        var body = await response.Content.ReadFromJsonAsync<CashSessionResponse>();

        Assert.Equal(("Faltó un billete", (decimal?)-10m, (decimal?)90m), (body!.Notes, body.Difference, body.CountedCash));
    }

    [Fact]
    public async Task Movements_need_a_valid_type_amount_and_reason()
    {
        var cashier = await factory.LoggedInCashierAsync();
        var session = await factory.FreshCashSessionAsync(cashier);

        var invalid = await cashier.PostAsJsonAsync($"/api/cash-sessions/{session.Id}/movements", new CashMovementRequest("loan", 0m, null));
        var errors = (await invalid.Content.ReadFromJsonAsync<ValidationBody>())!.Errors;
        (await MoveAsync(cashier, session.Id, CashMovementType.Withdrawal, 50m, "Compra de hielo")).EnsureSuccessStatusCode();
        var movements = await cashier.GetFromJsonAsync<List<CashMovementResponse>>($"/api/cash-sessions/{session.Id}/movements");

        Assert.Equal(["invalid_type"], errors["type"]);
        Assert.Equal(["must_be_positive"], errors["amount"]);
        Assert.Equal(["required"], errors["reason"]);
        var movement = Assert.Single(movements!);
        Assert.Equal((CashMovementType.Withdrawal, 50m, "Compra de hielo", "Cajero"), (movement.Type, movement.Amount, movement.Reason, movement.CreatedByName));
    }

    [Fact]
    public async Task Only_the_admin_cancels_sales_of_a_closed_register_and_the_close_out_stays_as_it_was()
    {
        var admin = await factory.LoggedInAdminAsync();
        var cashier = await factory.LoggedInCashierAsync();
        var product = await admin.CreateProductAsync(40m);
        var session = await factory.FreshCashSessionAsync(cashier, 0m);
        var sale = await cashier.SellAsync(product);
        await CloseAsync(cashier, session.Id, 40m);

        var byCashier = await CancelAsync(cashier, sale.Id);
        var byAdmin = await CancelAsync(admin, sale.Id, "Devolución");
        var detail = await admin.GetFromJsonAsync<CashSessionDetailResponse>($"/api/cash-sessions/{session.Id}");

        Assert.Equal("cash_session_closed", (await byCashier.Content.ReadFromJsonAsync<ErrorBody>())!.Error);
        Assert.Equal(HttpStatusCode.OK, byAdmin.StatusCode);
        Assert.Equal(((decimal?)40m, (decimal?)0m), (detail!.Session.ExpectedCash, detail.Session.Difference));
        // The breakdown keeps adding up to the frozen expected cash.
        Assert.Equal((1, 40m), (detail.Session.SalesCount, detail.Session.CashSales));
        var late = Assert.Single(detail.LateCancellations);
        Assert.Equal((sale.Folio, 40m, 40m, "Devolución"), (late.Folio, late.Total, late.CashAmount, late.Reason));
    }

    [Fact]
    public async Task The_close_out_history_is_admin_only()
    {
        var admin = await factory.LoggedInAdminAsync();
        var cashier = await factory.LoggedInCashierAsync();
        var session = await factory.FreshCashSessionAsync(cashier, 10m);
        await CloseAsync(cashier, session.Id, 10m);

        var history = await admin.GetFromJsonAsync<List<CashSessionResponse>>("/api/cash-sessions");
        var cashierHistory = await cashier.GetAsync("/api/cash-sessions");
        var cashierDetail = await cashier.GetAsync($"/api/cash-sessions/{session.Id}");
        var cashierMovements = await cashier.GetAsync($"/api/cash-sessions/{session.Id}/movements");

        Assert.Contains(history!, s => s.Id == session.Id && s.Difference == 0m);
        Assert.Equal(HttpStatusCode.Forbidden, cashierHistory.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, cashierDetail.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, cashierMovements.StatusCode);
    }

    [Fact]
    public async Task Reports_split_counter_and_wholesale_sales_and_skip_cancelled_ones()
    {
        var admin = await factory.LoggedInAdminAsync();
        var cashier = await factory.LoggedInCashierAsync();
        var product = await admin.CreateProductAsync(10m, 8m);
        await factory.FreshCashSessionAsync(cashier);
        var byDayBefore = await admin.GetFromJsonAsync<SalesReportResponse>("/api/reports/sales?groupBy=day");
        var byMethodBefore = await admin.GetFromJsonAsync<SalesReportResponse>("/api/reports/sales?groupBy=method");

        await cashier.RecordSaleAsync(Sale([(product.Id, 3)], null, [Cash(30m)]));
        await cashier.RecordSaleAsync(Sale([(product.Id, 10)], true, [Transfer(80m)]));
        await CancelAsync(cashier, (await cashier.SellAsync(product)).Id);

        var byDay = await admin.GetFromJsonAsync<SalesReportResponse>("/api/reports/sales?groupBy=day");
        var byProduct = await admin.GetFromJsonAsync<SalesReportResponse>("/api/reports/sales?groupBy=product");
        var byMethod = await admin.GetFromJsonAsync<SalesReportResponse>("/api/reports/sales?groupBy=method");
        var wholesaleOnly = await admin.GetFromJsonAsync<SalesReportResponse>("/api/reports/sales?groupBy=product&wholesale=true");
        var forCashier = await cashier.GetAsync("/api/reports/sales");
        var invalid = await admin.GetAsync("/api/reports/sales?groupBy=week");

        Assert.Equal((2, 110m, 30m, 80m, 1),
            (byDay!.SalesCount - byDayBefore!.SalesCount, byDay.Total - byDayBefore.Total, byDay.RetailTotal - byDayBefore.RetailTotal,
             byDay.WholesaleTotal - byDayBefore.WholesaleTotal, byDay.CancelledCount - byDayBefore.CancelledCount));
        var row = Assert.Single(byProduct!.Rows, r => r.Key == product.Id.ToString());
        Assert.Equal((product.Name, 2, 13, 110m, 30m, 80m), (row.Label, row.SalesCount, row.Pieces, row.Amount, row.RetailAmount, row.WholesaleAmount));
        var wholesaleRow = Assert.Single(wholesaleOnly!.Rows, r => r.Key == product.Id.ToString());
        Assert.Equal((10, 80m, 0m), (wholesaleRow.Pieces, wholesaleRow.Amount, wholesaleRow.RetailAmount));
        decimal MethodDelta(string method) =>
            byMethod!.Rows.Single(r => r.Key == method).Amount - (byMethodBefore!.Rows.SingleOrDefault(r => r.Key == method)?.Amount ?? 0m);
        Assert.Equal((30m, 80m), (MethodDelta(SalePaymentMethod.Cash), MethodDelta(SalePaymentMethod.Transfer)));
        Assert.Equal(HttpStatusCode.Forbidden, forCashier.StatusCode);
        Assert.Equal(["invalid_value"], (await invalid.Content.ReadFromJsonAsync<ValidationBody>())!.Errors["groupBy"]);
    }
}
