using System.Net;
using System.Net.Http.Json;
using LeavenOps.Api.Modules.Sales;
using static LeavenOps.Api.Tests.SalesTestData;
using static LeavenOps.Api.Tests.TestClients;

namespace LeavenOps.Api.Tests;

[Collection(ApiCollection.Name)]
public class SalesTests(ApiFactory factory)
{
    private static SalePaymentRequest Cash(decimal amount, decimal? received = null) =>
        new(SalePaymentMethod.Cash, amount, received, null);

    private static SalePaymentRequest Transfer(decimal amount, string? reference = null) =>
        new(SalePaymentMethod.Transfer, amount, null, reference);

    [Fact]
    public async Task Selling_needs_an_open_cash_session_and_only_one_can_be_open()
    {
        var admin = await factory.LoggedInAdminAsync();
        var product = await admin.CreateProductAsync(10m);
        await factory.CloseOpenCashSessionsAsync();

        var noSession = await admin.PostAsJsonAsync("/api/sales", Sale([(product.Id, 1)], null, [Cash(10m)]));
        var current = await admin.CurrentCashSessionAsync();
        var opened = await admin.PostAsJsonAsync("/api/cash-sessions", new OpenCashSessionRequest(0m));
        var session = await opened.Content.ReadFromJsonAsync<CashSessionResponse>();
        var second = await admin.PostAsJsonAsync("/api/cash-sessions", new OpenCashSessionRequest(100m));

        Assert.Equal(HttpStatusCode.Conflict, noSession.StatusCode);
        Assert.Equal("no_open_cash_session", (await noSession.Content.ReadFromJsonAsync<ErrorBody>())!.Error);
        Assert.Null(current);
        Assert.Equal(HttpStatusCode.Created, opened.StatusCode);
        Assert.Equal((CashSessionStatus.Open, 0m, "Admin"), (session!.Status, session.OpeningAmount, session.OpenedByName));
        Assert.StartsWith("K-", session.Folio);
        Assert.Equal(7, session.Id.Version);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Equal("cash_session_open", (await second.Content.ReadFromJsonAsync<ErrorBody>())!.Error);
    }

    [Fact]
    public async Task The_opening_amount_is_required_and_not_negative()
    {
        var cashier = await factory.LoggedInCashierAsync();
        await factory.CloseOpenCashSessionsAsync();

        var missing = await cashier.PostAsJsonAsync("/api/cash-sessions", new OpenCashSessionRequest(null));
        var negative = await cashier.PostAsJsonAsync("/api/cash-sessions", new OpenCashSessionRequest(-1m));

        Assert.Equal(["required"], (await missing.Content.ReadFromJsonAsync<ValidationBody>())!.Errors["openingAmount"]);
        Assert.Equal(["must_be_positive"], (await negative.Content.ReadFromJsonAsync<ValidationBody>())!.Errors["openingAmount"]);
    }

    [Fact]
    public async Task A_cashier_opens_the_register()
    {
        var cashier = await factory.LoggedInCashierAsync();

        var session = await factory.FreshCashSessionAsync(cashier, 350.5m);

        Assert.Equal(("Cajero", 350.5m), (session.OpenedByName, session.OpeningAmount));
        Assert.Equal(session.Id, (await cashier.CurrentCashSessionAsync())!.Id);
    }

    [Fact]
    public async Task The_server_prices_the_sale_and_computes_the_change()
    {
        var admin = await factory.LoggedInAdminAsync();
        var concha = await admin.CreateProductAsync(14m);
        var coffee = await admin.CreateProductAsync(25.5m);
        await factory.FreshCashSessionAsync(admin);

        var sale = await admin.RecordSaleAsync(Sale([(concha.Id, 3), (coffee.Id, 2)], null, [Cash(93m, 100m)]));

        Assert.StartsWith("V-", sale.Folio);
        Assert.Equal((93m, 0m, 93m, SaleStatus.Confirmed, false), (sale.Subtotal, sale.Discount, sale.Total, sale.Status, sale.IsWholesale));
        Assert.Equal([(1, concha.Name, 14m, 3, 42m), (2, coffee.Name, 25.5m, 2, 51m)],
            sale.Items.Select(i => (i.LineNumber, i.ProductName, i.UnitPrice, i.Quantity, i.Amount)));
        Assert.All(sale.Items, i => Assert.Equal(PriceType.Retail, i.PriceType));
        var payment = Assert.Single(sale.Payments);
        Assert.Equal((SalePaymentMethod.Cash, 93m, (decimal?)100m, (decimal?)7m), (payment.Method, payment.Amount, payment.Received, payment.Change));
    }

    [Fact]
    public async Task The_received_amount_is_optional()
    {
        var admin = await factory.LoggedInAdminAsync();
        var product = await admin.CreateProductAsync(12m);
        await factory.FreshCashSessionAsync(admin);

        var sale = await admin.RecordSaleAsync(Sale([(product.Id, 1)], null, [Cash(12m)]));

        Assert.Equal(((decimal?)null, (decimal?)null), (sale.Payments[0].Received, sale.Payments[0].Change));
    }

    [Fact]
    public async Task A_wholesale_sale_uses_wholesale_prices_where_they_exist_from_one_piece()
    {
        var admin = await factory.LoggedInAdminAsync();
        var withWholesale = await admin.CreateProductAsync(14m, 11m);
        var regularOnly = await admin.CreateProductAsync(20m);
        await factory.FreshCashSessionAsync(admin);

        var sale = await admin.RecordSaleAsync(Sale([(withWholesale.Id, 1), (regularOnly.Id, 2)], true, [Transfer(51m)]));

        Assert.True(sale.IsWholesale);
        Assert.Equal([(11m, PriceType.Wholesale), (20m, PriceType.Retail)], sale.Items.Select(i => (i.UnitPrice, i.PriceType)));
        Assert.Equal(51m, sale.Total);
    }

    [Fact]
    public async Task A_discount_needs_a_reason_and_must_be_less_than_the_subtotal()
    {
        var cashier = await factory.LoggedInCashierAsync();
        var admin = await factory.LoggedInAdminAsync();
        var product = await admin.CreateProductAsync(15m);
        await factory.FreshCashSessionAsync(cashier);
        var lines = new[] { (product.Id, 2) };

        var noReason = await cashier.PostAsJsonAsync("/api/sales", Sale(lines, null, [Cash(25m)], 5m));
        var tooHigh = await cashier.PostAsJsonAsync("/api/sales", Sale(lines, null, [Cash(0.01m)], 30m, "Regalo"));
        var sale = await cashier.RecordSaleAsync(Sale(lines, null, [Cash(25m)], 5m, "  Cliente frecuente "));

        Assert.Equal(["required"], (await noReason.Content.ReadFromJsonAsync<ValidationBody>())!.Errors["discountReason"]);
        Assert.Equal(["discount_too_high"], (await tooHigh.Content.ReadFromJsonAsync<ValidationBody>())!.Errors["discount"]);
        Assert.Equal((30m, 5m, 25m, "Cliente frecuente"), (sale.Subtotal, sale.Discount, sale.Total, sale.DiscountReason));
    }

    [Fact]
    public async Task Mixed_payments_must_add_up_to_the_total()
    {
        var admin = await factory.LoggedInAdminAsync();
        var product = await admin.CreateProductAsync(50m);
        await factory.FreshCashSessionAsync(admin);
        var lines = new[] { (product.Id, 2) };

        var mismatch = await admin.PostAsJsonAsync("/api/sales", Sale(lines, null, [Cash(40m), Transfer(50m)]));
        var receivedLow = await admin.PostAsJsonAsync("/api/sales", Sale(lines, null, [Cash(40m, 30m), Transfer(60m)]));
        var duplicate = await admin.PostAsJsonAsync("/api/sales", Sale(lines, null, [Cash(50m), Cash(50m)]));
        var sale = await admin.RecordSaleAsync(Sale(lines, null, [Transfer(60m, " 123456 "), Cash(40m, 50m)]));

        Assert.Equal(["payments_mismatch"], (await mismatch.Content.ReadFromJsonAsync<ValidationBody>())!.Errors["payments"]);
        Assert.Equal(["received_too_low"], (await receivedLow.Content.ReadFromJsonAsync<ValidationBody>())!.Errors["payments[0].received"]);
        Assert.Equal(["duplicate_payment_method"], (await duplicate.Content.ReadFromJsonAsync<ValidationBody>())!.Errors["payments[1].method"]);
        Assert.Equal([(SalePaymentMethod.Cash, 40m, (decimal?)10m, (string?)null), (SalePaymentMethod.Transfer, 60m, null, "123456")],
            sale.Payments.Select(p => (p.Method, p.Amount, p.Change, p.Reference)));
    }

    [Fact]
    public async Task Invalid_lines_are_rejected()
    {
        var admin = await factory.LoggedInAdminAsync();
        var product = await admin.CreateProductAsync(10m);
        var inactive = await admin.CreateProductAsync(10m);
        (await admin.PatchAsJsonAsync($"/api/products/{inactive.Id}/active", new { isActive = false })).EnsureSuccessStatusCode();
        await factory.FreshCashSessionAsync(admin);

        var empty = await admin.PostAsJsonAsync("/api/sales", Sale([], null, [Cash(10m)]));
        var zero = await admin.PostAsJsonAsync("/api/sales", Sale([(product.Id, 0)], null, [Cash(10m)]));
        var unknown = await admin.PostAsJsonAsync("/api/sales", Sale([(Guid.NewGuid(), 1)], null, [Cash(10m)]));
        var disabled = await admin.PostAsJsonAsync("/api/sales", Sale([(inactive.Id, 1)], null, [Cash(10m)]));

        Assert.Equal(["required"], (await empty.Content.ReadFromJsonAsync<ValidationBody>())!.Errors["items"]);
        Assert.Equal(["must_be_positive"], (await zero.Content.ReadFromJsonAsync<ValidationBody>())!.Errors["items[0].quantity"]);
        Assert.Equal(["not_found"], (await unknown.Content.ReadFromJsonAsync<ValidationBody>())!.Errors["items[0].productId"]);
        Assert.Equal(["product_inactive"], (await disabled.Content.ReadFromJsonAsync<ValidationBody>())!.Errors["items[0].productId"]);
    }

    [Fact]
    public async Task Sending_the_same_sale_twice_saves_it_once()
    {
        var admin = await factory.LoggedInAdminAsync();
        var product = await admin.CreateProductAsync(10m);
        await factory.FreshCashSessionAsync(admin);
        var request = Sale([(product.Id, 1)], null, [Cash(10m)]);

        var first = await admin.PostAsJsonAsync("/api/sales", request);
        var second = await admin.PostAsJsonAsync("/api/sales", request);
        var list = await admin.GetFromJsonAsync<List<SaleSummaryResponse>>($"/api/sales?productId={product.Id}");

        Assert.Equal((HttpStatusCode.Created, HttpStatusCode.OK), (first.StatusCode, second.StatusCode));
        Assert.Equal((await first.Content.ReadFromJsonAsync<SaleResponse>())!.Id, (await second.Content.ReadFromJsonAsync<SaleResponse>())!.Id);
        Assert.Single(list!);
    }

    [Fact]
    public async Task Changing_a_price_does_not_change_past_sales()
    {
        var admin = await factory.LoggedInAdminAsync();
        var product = await admin.CreateProductAsync(10m);
        await factory.FreshCashSessionAsync(admin);
        var sale = await admin.SellAsync(product, 2);

        await admin.PostAsJsonAsync($"/api/products/{product.Id}/price", new SetPriceRequest(PriceType.Retail, 12m));
        var reloaded = await admin.GetFromJsonAsync<SaleResponse>($"/api/sales/{sale.Id}");

        Assert.Equal((10m, 20m), (reloaded!.Items[0].UnitPrice, reloaded.Total));
    }

    [Fact]
    public async Task A_register_left_open_from_a_previous_day_must_be_closed_before_selling()
    {
        var admin = await factory.LoggedInAdminAsync();
        var product = await admin.CreateProductAsync(10m);
        var session = await factory.FreshCashSessionAsync(admin);
        await factory.ExecuteSqlAsync($"UPDATE cash_sessions SET business_date = business_date - 1 WHERE id = '{session.Id}'");

        var response = await admin.PostAsJsonAsync("/api/sales", Sale([(product.Id, 1)], null, [Cash(10m)]));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("cash_session_outdated", (await response.Content.ReadFromJsonAsync<ErrorBody>())!.Error);
    }

    [Fact]
    public async Task The_current_register_shows_its_running_totals()
    {
        var admin = await factory.LoggedInAdminAsync();
        var product = await admin.CreateProductAsync(30m);
        await factory.FreshCashSessionAsync(admin, 200m);

        await admin.RecordSaleAsync(Sale([(product.Id, 1)], null, [Cash(30m)]));
        await admin.RecordSaleAsync(Sale([(product.Id, 2)], null, [Cash(20m, 20m), Transfer(40m)]));
        var current = await admin.CurrentCashSessionAsync();

        Assert.Equal((2, 50m, 40m, 200m), (current!.SalesCount, current.CashSales, current.TransferSales, current.OpeningAmount));
        Assert.Null(current.ExpectedCash);
    }

    [Fact]
    public async Task The_cashier_only_sees_sales_of_the_open_register()
    {
        var admin = await factory.LoggedInAdminAsync();
        var cashier = await factory.LoggedInCashierAsync();
        var product = await admin.CreateProductAsync(10m);
        await factory.FreshCashSessionAsync(cashier);
        var earlier = await cashier.SellAsync(product);
        await factory.FreshCashSessionAsync(cashier);
        var current = await cashier.SellAsync(product);

        var cashierList = await cashier.GetFromJsonAsync<List<SaleSummaryResponse>>($"/api/sales?productId={product.Id}");
        var cashierEarlier = await cashier.GetAsync($"/api/sales/{earlier.Id}");
        var adminList = await admin.GetFromJsonAsync<List<SaleSummaryResponse>>($"/api/sales?productId={product.Id}");
        var adminEarlier = await admin.GetAsync($"/api/sales/{earlier.Id}");

        Assert.Equal([current.Id], cashierList!.Select(s => s.Id));
        Assert.Equal(HttpStatusCode.NotFound, cashierEarlier.StatusCode);
        Assert.Equal([current.Id, earlier.Id], adminList!.Select(s => s.Id));
        Assert.Equal(HttpStatusCode.OK, adminEarlier.StatusCode);
    }

    [Fact]
    public async Task Sales_are_listed_with_their_pieces_and_payment_methods()
    {
        var admin = await factory.LoggedInAdminAsync();
        var product = await admin.CreateProductAsync(10m, 8m);
        await factory.FreshCashSessionAsync(admin);
        var sale = await admin.RecordSaleAsync(Sale([(product.Id, 3)], true, [Transfer(4m), Cash(20m)]));

        var list = await admin.GetFromJsonAsync<List<SaleSummaryResponse>>($"/api/sales?productId={product.Id}&wholesale=true&method=transfer");
        var retail = await admin.GetFromJsonAsync<List<SaleSummaryResponse>>($"/api/sales?productId={product.Id}&wholesale=false");

        var summary = Assert.Single(list!);
        Assert.Equal((sale.Folio, 3, 24m, true), (summary.Folio, summary.Pieces, summary.Total, summary.IsWholesale));
        Assert.Equal([SalePaymentMethod.Cash, SalePaymentMethod.Transfer], summary.Methods);
        Assert.Empty(retail!);
    }

    [Fact]
    public async Task Replaying_a_key_does_not_show_the_cashier_a_sale_of_a_closed_register()
    {
        var admin = await factory.LoggedInAdminAsync();
        var cashier = await factory.LoggedInCashierAsync();
        var product = await admin.CreateProductAsync(10m);
        await factory.FreshCashSessionAsync(cashier);
        var request = Sale([(product.Id, 1)], null, [Cash(10m)]);
        await cashier.RecordSaleAsync(request);
        await factory.FreshCashSessionAsync(cashier);

        var replay = await cashier.PostAsJsonAsync("/api/sales", request);

        Assert.Equal(HttpStatusCode.Conflict, replay.StatusCode);
        Assert.Equal("idempotency_key_used", (await replay.Content.ReadFromJsonAsync<ErrorBody>())!.Error);
    }

    [Fact]
    public async Task Anonymous_users_cannot_sell()
    {
        var anonymous = factory.CreateApiClient();

        var response = await anonymous.PostAsJsonAsync("/api/sales", new RecordSaleRequest(Guid.NewGuid(), null, null, null, null, null));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
