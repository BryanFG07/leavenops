using System.Net;
using System.Net.Http.Json;
using LeavenOps.Api.Modules.Production;
using LeavenOps.Api.Modules.Sales;
using LeavenOps.Api.Shared.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static LeavenOps.Api.Tests.SalesTestData;

namespace LeavenOps.Api.Tests;

[Collection(ApiCollection.Name)]
public class ProductionTests(ApiFactory factory)
{
    private static SalePaymentRequest Cash(decimal amount) => new(SalePaymentMethod.Cash, amount, null, null);

    // First error code per field of a 400 response.
    private static async Task<Dictionary<string, string>> ErrorsAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<TestClients.ValidationBody>();
        return body!.Errors.ToDictionary(e => e.Key, e => e.Value[0]);
    }

    private static async Task<ProductResponse> TrackedProductAsync(HttpClient admin, decimal price = 10m)
    {
        var product = await admin.CreateProductAsync(price);
        var response = await admin.PatchAsJsonAsync($"/api/products/{product.Id}/stock-tracking", new StockTrackingRequest(true));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ProductResponse>())!;
    }

    private static async Task<List<ProductMovementResponse>> ProduceAsync(HttpClient client, params (Guid ProductId, int Quantity)[] items)
    {
        var response = await client.PostAsJsonAsync("/api/product-movements/production",
            new RecordProductionRequest(Guid.NewGuid(), items.Select(i => new ProductionLineRequest(i.ProductId, i.Quantity)).ToList()));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<List<ProductMovementResponse>>())!;
    }

    private static async Task<ProductMovementResponse> WasteAsync(HttpClient client, Guid productId, int quantity,
        string reason = WasteReason.Stale, string? notes = null)
    {
        var response = await client.PostAsJsonAsync("/api/product-movements/waste",
            new RecordWasteRequest(Guid.NewGuid(), productId, quantity, reason, notes));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<List<ProductMovementResponse>>())!.Single();
    }

    private static async Task<ProductStockResponse> StockAsync(HttpClient client, Guid productId, DateOnly? date = null)
    {
        var day = await client.GetFromJsonAsync<ProductStockDayResponse>($"/api/product-stock{(date is null ? "" : $"?date={date:yyyy-MM-dd}")}");
        return day!.Items.Single(i => i.ProductId == productId);
    }

    private async Task<int> StoredStockAsync(Guid productId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var stored = await db.Products.Where(p => p.Id == productId).Select(p => p.CurrentStock).SingleAsync();
        var sum = await db.ProductMovements.Where(m => m.ProductId == productId).SumAsync(m => m.Quantity);
        Assert.Equal(sum, stored);
        return stored;
    }

    [Fact]
    public async Task Production_adds_sales_take_cancellations_return_and_waste_takes_pieces()
    {
        var admin = await factory.LoggedInAdminAsync();
        var concha = await TrackedProductAsync(admin, 14m);
        await factory.FreshCashSessionAsync(admin);

        await ProduceAsync(admin, (concha.Id, 30));
        await ProduceAsync(admin, (concha.Id, 10));
        var sale = await admin.RecordSaleAsync(Sale([(concha.Id, 4), (concha.Id, 1)], null, [Cash(70m)]));
        var waste = await WasteAsync(admin, concha.Id, 3, WasteReason.Burnt);
        var beforeCancel = await StockAsync(admin, concha.Id);
        (await admin.PostAsJsonAsync($"/api/sales/{sale.Id}/cancel", new CancelSaleRequest("Error"))).EnsureSuccessStatusCode();
        var afterCancel = await StockAsync(admin, concha.Id);

        Assert.Equal((40, 5, 3, 32), (beforeCancel.Produced, beforeCancel.Sold, beforeCancel.Waste, beforeCancel.Available));
        Assert.Equal((40, 0, 3, 37), (afterCancel.Produced, afterCancel.Sold, afterCancel.Waste, afterCancel.Available));
        Assert.Equal((WasteReason.Burnt, 14m, -3), (waste.WasteReason, waste.UnitPrice, waste.Quantity));
        Assert.Equal(37, await StoredStockAsync(concha.Id));
        Assert.Equal(37, (await admin.GetFromJsonAsync<List<ProductResponse>>("/api/products"))!.Single(p => p.Id == concha.Id).CurrentStock);
    }

    [Fact]
    public async Task Selling_more_than_available_is_allowed_and_leaves_a_negative_stock()
    {
        var admin = await factory.LoggedInAdminAsync();
        var oreja = await TrackedProductAsync(admin);
        await factory.FreshCashSessionAsync(admin);

        await ProduceAsync(admin, (oreja.Id, 2));
        await admin.RecordSaleAsync(Sale([(oreja.Id, 3)], null, [Cash(30m)]));

        Assert.Equal(-1, (await StockAsync(admin, oreja.Id)).Available);
        Assert.Equal(-1, await StoredStockAsync(oreja.Id));
    }

    [Fact]
    public async Task Products_that_do_not_track_stock_get_no_movements_and_cannot_be_produced()
    {
        var admin = await factory.LoggedInAdminAsync();
        var coffee = await admin.CreateProductAsync(25m);
        await factory.FreshCashSessionAsync(admin);

        await admin.RecordSaleAsync(Sale([(coffee.Id, 2)], null, [Cash(50m)]));
        var produce = await admin.PostAsJsonAsync("/api/product-movements/production",
            new RecordProductionRequest(Guid.NewGuid(), [new ProductionLineRequest(coffee.Id, 5)]));
        var stock = await admin.GetFromJsonAsync<ProductStockDayResponse>("/api/product-stock");

        Assert.Equal(HttpStatusCode.BadRequest, produce.StatusCode);
        Assert.Equal("not_tracked", (await ErrorsAsync(produce))["items[0].productId"]);
        Assert.DoesNotContain(stock!.Items, i => i.ProductId == coffee.Id);
        Assert.Equal(0, await StoredStockAsync(coffee.Id));
    }

    [Fact]
    public async Task Turning_stock_tracking_off_keeps_the_pieces_and_a_later_cancel_returns_only_what_was_taken()
    {
        var admin = await factory.LoggedInAdminAsync();
        var bolillo = await TrackedProductAsync(admin, 3m);
        await factory.FreshCashSessionAsync(admin);
        await ProduceAsync(admin, (bolillo.Id, 10));
        var tracked = await admin.RecordSaleAsync(Sale([(bolillo.Id, 2)], null, [Cash(6m)]));

        await admin.PatchAsJsonAsync($"/api/products/{bolillo.Id}/stock-tracking", new StockTrackingRequest(false));
        var untracked = await admin.RecordSaleAsync(Sale([(bolillo.Id, 4)], null, [Cash(12m)]));
        await admin.PostAsJsonAsync($"/api/sales/{untracked.Id}/cancel", new CancelSaleRequest("Error"));
        await admin.PatchAsJsonAsync($"/api/products/{bolillo.Id}/stock-tracking", new StockTrackingRequest(true));
        await admin.PostAsJsonAsync($"/api/sales/{tracked.Id}/cancel", new CancelSaleRequest("Error"));

        Assert.Equal(10, await StoredStockAsync(bolillo.Id));
    }

    [Fact]
    public async Task Production_and_waste_validate_their_input()
    {
        var admin = await factory.LoggedInAdminAsync();
        var product = await TrackedProductAsync(admin);

        var noKey = await admin.PostAsJsonAsync("/api/product-movements/production", new RecordProductionRequest(null, []));
        var bad = await admin.PostAsJsonAsync("/api/product-movements/production", new RecordProductionRequest(Guid.NewGuid(),
            [new ProductionLineRequest(product.Id, 0), new ProductionLineRequest(product.Id, 1), new ProductionLineRequest(Guid.NewGuid(), 10_000)]));
        var missing = await admin.PostAsJsonAsync("/api/product-movements/production",
            new RecordProductionRequest(Guid.NewGuid(), [new ProductionLineRequest(Guid.NewGuid(), 1)]));
        var badReason = await admin.PostAsJsonAsync("/api/product-movements/waste",
            new RecordWasteRequest(Guid.NewGuid(), product.Id, 1, "lost", null));
        var otherWithoutNotes = await admin.PostAsJsonAsync("/api/product-movements/waste",
            new RecordWasteRequest(Guid.NewGuid(), product.Id, 1, WasteReason.Other, "  "));

        Assert.Equal("required", (await ErrorsAsync(noKey))["idempotencyKey"]);
        var errors = await ErrorsAsync(bad);
        Assert.Equal(("must_be_positive", "duplicate", "too_large"),
            (errors["items[0].quantity"], errors["items[1].productId"], errors["items[2].quantity"]));
        Assert.Equal("not_found", (await ErrorsAsync(missing))["items[0].productId"]);
        Assert.Equal("invalid_reason", (await ErrorsAsync(badReason))["reason"]);
        Assert.Equal("required", (await ErrorsAsync(otherWithoutNotes))["notes"]);
        Assert.Equal(0, await StoredStockAsync(product.Id));
    }

    [Fact]
    public async Task A_resent_production_or_waste_does_not_add_pieces_twice()
    {
        var admin = await factory.LoggedInAdminAsync();
        var product = await TrackedProductAsync(admin);
        var production = new RecordProductionRequest(Guid.NewGuid(), [new ProductionLineRequest(product.Id, 12)]);
        var waste = new RecordWasteRequest(Guid.NewGuid(), product.Id, 2, WasteReason.Gift, null);

        var first = await admin.PostAsJsonAsync("/api/product-movements/production", production);
        var again = await admin.PostAsJsonAsync("/api/product-movements/production", production);
        await admin.PostAsJsonAsync("/api/product-movements/waste", waste);
        var wasteAgain = await admin.PostAsJsonAsync("/api/product-movements/waste", waste);

        Assert.Equal((HttpStatusCode.Created, HttpStatusCode.OK, HttpStatusCode.OK),
            (first.StatusCode, again.StatusCode, wasteAgain.StatusCode));
        Assert.Equal((await first.Content.ReadFromJsonAsync<List<ProductMovementResponse>>())!.Single().Id,
            (await again.Content.ReadFromJsonAsync<List<ProductMovementResponse>>())!.Single().Id);
        Assert.Equal(10, await StoredStockAsync(product.Id));
    }

    [Fact]
    public async Task A_production_or_waste_is_reversed_once_and_sales_are_not_reversed_here()
    {
        var admin = await factory.LoggedInAdminAsync();
        var product = await TrackedProductAsync(admin);
        await factory.FreshCashSessionAsync(admin);
        var produced = (await ProduceAsync(admin, (product.Id, 20))).Single();
        var waste = await WasteAsync(admin, product.Id, 5);
        var sale = await admin.RecordSaleAsync(Sale([(product.Id, 1)], null, [Cash(10m)]));
        var saleMovement = (await admin.GetFromJsonAsync<List<ProductMovementResponse>>("/api/product-movements"))!
            .Single(m => m.SaleId == sale.Id);

        var undoWaste = await admin.PostAsJsonAsync($"/api/product-movements/{waste.Id}/reverse", new ReverseProductMovementRequest("Era buena"));
        var twice = await admin.PostAsJsonAsync($"/api/product-movements/{waste.Id}/reverse", new ReverseProductMovementRequest(null));
        var undoSale = await admin.PostAsJsonAsync($"/api/product-movements/{saleMovement.Id}/reverse", new ReverseProductMovementRequest(null));
        var undoProduction = await admin.PostAsJsonAsync($"/api/product-movements/{produced.Id}/reverse", new ReverseProductMovementRequest(null));
        var stock = await StockAsync(admin, product.Id);
        var movements = await admin.GetFromJsonAsync<List<ProductMovementResponse>>("/api/product-movements");

        Assert.Equal(HttpStatusCode.Created, undoWaste.StatusCode);
        Assert.Equal("already_reversed", (await twice.Content.ReadFromJsonAsync<TestClients.ErrorBody>())!.Error);
        Assert.Equal("not_reversible", (await undoSale.Content.ReadFromJsonAsync<TestClients.ErrorBody>())!.Error);
        Assert.Equal(HttpStatusCode.Created, undoProduction.StatusCode);
        // Reversals count against what they undo.
        Assert.Equal((0, 1, 0, -1), (stock.Produced, stock.Sold, stock.Waste, stock.Available));
        Assert.True(movements!.Single(m => m.Id == waste.Id).IsReversed);
        Assert.Equal("Era buena", movements.Single(m => m.ReversesId == waste.Id).Notes);
        Assert.Equal(-1, await StoredStockAsync(product.Id));
    }

    [Fact]
    public async Task The_cashier_records_and_reverses_only_their_own_entries_of_today()
    {
        var admin = await factory.LoggedInAdminAsync();
        var cashier = await factory.LoggedInCashierAsync();
        var product = await TrackedProductAsync(admin);
        var byAdmin = (await ProduceAsync(admin, (product.Id, 8))).Single();
        var own = (await ProduceAsync(cashier, (product.Id, 4))).Single();
        var ownWaste = await WasteAsync(cashier, product.Id, 1, WasteReason.Staff);
        var yesterday = await WasteAsync(cashier, product.Id, 1);
        await factory.ExecuteSqlAsync($"UPDATE product_movements SET business_date = business_date - 1 WHERE id = '{yesterday.Id}'");

        var others = await cashier.PostAsJsonAsync($"/api/product-movements/{byAdmin.Id}/reverse", new ReverseProductMovementRequest(null));
        var old = await cashier.PostAsJsonAsync($"/api/product-movements/{yesterday.Id}/reverse", new ReverseProductMovementRequest(null));
        var mine = await cashier.PostAsJsonAsync($"/api/product-movements/{own.Id}/reverse", new ReverseProductMovementRequest(null));
        var mineWaste = await cashier.PostAsJsonAsync($"/api/product-movements/{ownWaste.Id}/reverse", new ReverseProductMovementRequest(null));
        var adminOld = await admin.PostAsJsonAsync($"/api/product-movements/{yesterday.Id}/reverse", new ReverseProductMovementRequest(null));
        var toggle = await cashier.PatchAsJsonAsync($"/api/products/{product.Id}/stock-tracking", new StockTrackingRequest(false));

        Assert.Equal((HttpStatusCode.Forbidden, HttpStatusCode.Forbidden), (others.StatusCode, old.StatusCode));
        Assert.Equal((HttpStatusCode.Created, HttpStatusCode.Created, HttpStatusCode.Created),
            (mine.StatusCode, mineWaste.StatusCode, adminOld.StatusCode));
        Assert.Equal(HttpStatusCode.Forbidden, toggle.StatusCode);
        Assert.Equal(8, await StoredStockAsync(product.Id));
    }

    [Fact]
    public async Task The_stock_of_a_past_day_shows_what_was_left_at_its_end()
    {
        var admin = await factory.LoggedInAdminAsync();
        var product = await TrackedProductAsync(admin);
        var old = (await ProduceAsync(admin, (product.Id, 6))).Single();
        await factory.ExecuteSqlAsync($"UPDATE product_movements SET business_date = business_date - 2 WHERE id = '{old.Id}'");
        await ProduceAsync(admin, (product.Id, 4));
        var today = (await admin.GetFromJsonAsync<ProductStockDayResponse>("/api/product-stock"))!.Date;

        var past = await StockAsync(admin, product.Id, today.AddDays(-1));
        var now = await StockAsync(admin, product.Id);

        Assert.Equal((0, 6), (past.Produced, past.Available));
        Assert.Equal((4, 10), (now.Produced, now.Available));
    }

    [Fact]
    public async Task A_key_used_for_production_is_rejected_on_waste_and_the_stock_verifies()
    {
        var admin = await factory.LoggedInAdminAsync();
        var product = await TrackedProductAsync(admin);
        var key = Guid.NewGuid();
        await admin.PostAsJsonAsync("/api/product-movements/production", new RecordProductionRequest(key, [new ProductionLineRequest(product.Id, 5)]));

        var reused = await admin.PostAsJsonAsync("/api/product-movements/waste", new RecordWasteRequest(key, product.Id, 1, WasteReason.Stale, null));
        var verify = await admin.GetFromJsonAsync<ProductStockVerifyResponse>("/api/product-stock/verify");
        var cashier = await factory.LoggedInCashierAsync();
        var cashierVerify = await cashier.GetAsync("/api/product-stock/verify");

        Assert.Equal("key_reused", (await ErrorsAsync(reused))["idempotencyKey"]);
        Assert.Equal(5, await StoredStockAsync(product.Id));
        Assert.True(verify!.Ok);
        Assert.Equal(HttpStatusCode.Forbidden, cashierVerify.StatusCode);
    }

    // A ticket whose lines are in the opposite order of the product ids, sold while productions of the same
    // products are saved, used to deadlock (sale items share-lock products before the ledger locked them).
    [Fact]
    public async Task Sales_and_productions_of_the_same_products_at_the_same_time_all_succeed()
    {
        var admin = await factory.LoggedInAdminAsync();
        var first = await TrackedProductAsync(admin);
        var second = await TrackedProductAsync(admin);
        var (low, high) = first.Id.CompareTo(second.Id) < 0 ? (first.Id, second.Id) : (second.Id, first.Id);
        await factory.FreshCashSessionAsync(admin);

        var tasks = Enumerable.Range(0, 12).Select(i => i % 2 == 0
            ? admin.PostAsJsonAsync("/api/sales", Sale([(high, 1), (low, 1)], null, [Cash(20m)]))
            : admin.PostAsJsonAsync("/api/product-movements/production", new RecordProductionRequest(Guid.NewGuid(),
                [new ProductionLineRequest(low, 3), new ProductionLineRequest(high, 3)])));
        var responses = await Task.WhenAll(tasks);

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.Created, r.StatusCode));
        Assert.Equal(18 - 6, await StoredStockAsync(low));
        Assert.Equal(18 - 6, await StoredStockAsync(high));
    }
}
