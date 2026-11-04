using System.Net;
using System.Net.Http.Json;
using LeavenOps.Api.Modules.Purchasing;
using static LeavenOps.Api.Tests.PurchaseTestData;
using static LeavenOps.Api.Tests.TestClients;

namespace LeavenOps.Api.Tests;

// E1 part 3: warnings, preview, corrections, cancellation and price history.
[Collection(ApiCollection.Name)]
public class PurchaseCorrectionsTests(ApiFactory factory)
{
    private record ConfirmationBody(string Error, List<PurchaseWarning> Warnings);

    [Fact]
    public async Task A_cost_30_percent_away_from_the_last_one_needs_confirmation()
    {
        var admin = await factory.LoggedInAdminAsync();
        var supplier = await admin.CreateSupplierAsync();
        var flour = await admin.CreateIngredientAsync();
        await admin.RecordAsync(Request(supplier.Id, DaysAgo(5), Line(flour.Id, 2m, 25m, 800m)));

        var slightlyHigher = await admin.PostAsJsonAsync("/api/purchases/preview",
            Request(supplier.Id, DaysAgo(2), Line(flour.Id, 1m, 25m, 500m)));
        var muchHigher = Request(supplier.Id, DaysAgo(1), Line(flour.Id, 1m, 25m, 520m));
        var unconfirmed = await admin.PostAsJsonAsync("/api/purchases", muchHigher);
        var body = await unconfirmed.Content.ReadFromJsonAsync<ConfirmationBody>();
        var confirmed = await admin.PostAsJsonAsync("/api/purchases", muchHigher with { AcknowledgeWarnings = true });
        var muchLower = await admin.PostAsJsonAsync("/api/purchases/preview",
            Request(supplier.Id, DaysAgo(1), Line(flour.Id, 1m, 25m, 100m)));

        Assert.Empty((await slightlyHigher.Content.ReadFromJsonAsync<PreviewResponse>())!.Warnings);
        Assert.Equal(HttpStatusCode.Conflict, unconfirmed.StatusCode);
        Assert.Equal("confirmation_required", body!.Error);
        var warning = Assert.Single(body.Warnings);
        Assert.Equal((PurchaseWarnings.PriceChange, 1, flour.Id, 16m, 20.8m),
            (warning.Code, warning.LineNumber, warning.IngredientId, warning.PreviousUnitCost, warning.UnitCost));
        Assert.Equal(HttpStatusCode.Created, confirmed.StatusCode);
        Assert.Equal(PurchaseWarnings.PriceChange,
            Assert.Single((await muchLower.Content.ReadFromJsonAsync<PreviewResponse>())!.Warnings).Code);
    }

    [Fact]
    public async Task Same_supplier_date_and_total_is_a_possible_duplicate()
    {
        var admin = await factory.LoggedInAdminAsync();
        var supplier = await admin.CreateSupplierAsync();
        var flour = await admin.CreateIngredientAsync();
        var first = await admin.RecordAsync(Request(supplier.Id, DaysAgo(1), Line(flour.Id, 1m, 25m, 400m)));

        var again = await admin.PostAsJsonAsync("/api/purchases", Request(supplier.Id, DaysAgo(1), Line(flour.Id, 1m, 25m, 400m)));
        var body = await again.Content.ReadFromJsonAsync<ConfirmationBody>();

        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        var warning = Assert.Single(body!.Warnings);
        Assert.Equal((PurchaseWarnings.PossibleDuplicate, first.Id, first.Folio), (warning.Code, warning.PurchaseId, warning.Folio));
    }

    [Fact]
    public async Task Preview_calculates_without_saving()
    {
        var admin = await factory.LoggedInAdminAsync();
        var supplier = await admin.CreateSupplierAsync();
        var flour = await admin.CreateIngredientAsync();

        var response = await admin.PostAsJsonAsync("/api/purchases/preview",
            Request(supplier.Id, DaysAgo(1), Line(flour.Id, 2m, 25m, 800m), Line(flour.Id, 1m, 1m, 20.5m)));
        var preview = await response.Content.ReadFromJsonAsync<PreviewResponse>();
        var list = await admin.GetFromJsonAsync<PurchaseListResponse>($"/api/purchases?supplierId={supplier.Id}");

        Assert.Equal(820.5m, preview!.Total);
        Assert.Equal((50m, 16m, 400m), (preview.Items[0].BaseQuantity, preview.Items[0].UnitCost, preview.Items[0].PackagePrice));
        Assert.Equal(0, list!.TotalCount);
    }

    [Fact]
    public async Task Cancelling_keeps_the_purchase_and_recalculates_the_last_cost()
    {
        var admin = await factory.LoggedInAdminAsync();
        var supplier = await admin.CreateSupplierAsync();
        var flour = await admin.CreateIngredientAsync();
        await admin.RecordAsync(Request(supplier.Id, DaysAgo(5), Line(flour.Id, 1m, 25m, 400m)));
        var latest = await admin.RecordAsync(Request(supplier.Id, DaysAgo(1), Line(flour.Id, 1m, 25m, 425m)));

        var cancel = await admin.PostAsJsonAsync($"/api/purchases/{latest.Id}/cancel", new CancelPurchaseRequest(" importe mal capturado "));
        var cancelled = await cancel.Content.ReadFromJsonAsync<PurchaseResponse>();
        var flourAfter = await admin.GetFromJsonAsync<Modules.Catalog.IngredientResponse>($"/api/ingredients/{flour.Id}");
        var list = await admin.GetFromJsonAsync<PurchaseListResponse>($"/api/purchases?supplierId={supplier.Id}");
        var again = await admin.PostAsJsonAsync($"/api/purchases/{latest.Id}/cancel", new CancelPurchaseRequest("otra vez"));
        var patch = await admin.PatchAsJsonAsync($"/api/purchases/{latest.Id}", new UpdatePurchaseRequest(PaymentMethod.Card, null));

        Assert.Equal(HttpStatusCode.OK, cancel.StatusCode);
        Assert.Equal(PurchaseStatus.Cancelled, cancelled!.Status);
        Assert.Equal("importe mal capturado", cancelled.CancelReason);
        Assert.Equal("Admin", cancelled.CancelledByName);
        Assert.NotNull(cancelled.CancelledAt);
        Assert.Equal(16m, flourAfter!.LastUnitCost);
        Assert.Equal(DaysAgo(5), flourAfter.LastPurchasedOn);
        Assert.Equal(2, list!.TotalCount);
        Assert.Equal(400m, list.PeriodTotal);
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Equal("already_cancelled", (await again.Content.ReadFromJsonAsync<ErrorBody>())!.Error);
        Assert.Equal(HttpStatusCode.Conflict, patch.StatusCode);
        Assert.Equal("purchase_cancelled", (await patch.Content.ReadFromJsonAsync<ErrorBody>())!.Error);
    }

    [Fact]
    public async Task Cancelling_the_only_purchase_clears_the_last_cost()
    {
        var admin = await factory.LoggedInAdminAsync();
        var supplier = await admin.CreateSupplierAsync();
        var flour = await admin.CreateIngredientAsync();
        var purchase = await admin.RecordAsync(Request(supplier.Id, DaysAgo(1), Line(flour.Id, 1m, 25m, 400m)));

        await admin.PostAsJsonAsync($"/api/purchases/{purchase.Id}/cancel", new CancelPurchaseRequest("duplicada"));
        var flourAfter = await admin.GetFromJsonAsync<Modules.Catalog.IngredientResponse>($"/api/ingredients/{flour.Id}");

        Assert.Null(flourAfter!.LastUnitCost);
        Assert.Null(flourAfter.LastPurchasedOn);
    }

    [Fact]
    public async Task Cancelling_requires_a_reason()
    {
        var admin = await factory.LoggedInAdminAsync();
        var supplier = await admin.CreateSupplierAsync();
        var flour = await admin.CreateIngredientAsync();
        var purchase = await admin.RecordAsync(Request(supplier.Id, DaysAgo(1), Line(flour.Id, 1m, 25m, 400m)));

        var response = await admin.PostAsJsonAsync($"/api/purchases/{purchase.Id}/cancel", new CancelPurchaseRequest("  "));
        var body = await response.Content.ReadFromJsonAsync<ValidationBody>();
        var reloaded = await admin.GetFromJsonAsync<PurchaseResponse>($"/api/purchases/{purchase.Id}");

        Assert.Equal(["required"], body!.Errors["reason"]);
        Assert.Equal(PurchaseStatus.Confirmed, reloaded!.Status);
    }

    [Fact]
    public async Task Payment_method_and_notes_can_be_corrected()
    {
        var admin = await factory.LoggedInAdminAsync();
        var supplier = await admin.CreateSupplierAsync();
        var flour = await admin.CreateIngredientAsync();
        var purchase = await admin.RecordAsync(Request(supplier.Id, DaysAgo(1), Line(flour.Id, 1m, 25m, 400m)));

        var response = await admin.PatchAsJsonAsync($"/api/purchases/{purchase.Id}",
            new UpdatePurchaseRequest(PaymentMethod.Transfer, " pagado desde la app "));
        var updated = await response.Content.ReadFromJsonAsync<PurchaseResponse>();
        var invalid = await admin.PatchAsJsonAsync($"/api/purchases/{purchase.Id}", new UpdatePurchaseRequest("credit", null));

        Assert.Equal(PaymentMethod.Transfer, updated!.PaymentMethod);
        Assert.Equal("pagado desde la app", updated.Notes);
        Assert.Equal(400m, updated.Total);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [Fact]
    public async Task Price_history_lists_confirmed_lines_newest_first()
    {
        var admin = await factory.LoggedInAdminAsync();
        var supplierA = await admin.CreateSupplierAsync();
        var supplierB = await admin.CreateSupplierAsync();
        var flour = await admin.CreateIngredientAsync();
        await admin.RecordAsync(Request(supplierA.Id, DaysAgo(9), Line(flour.Id, 2m, 25m, 800m, brand: "Selecta")));
        var cancelled = await admin.RecordAsync(Request(supplierB.Id, DaysAgo(4), Line(flour.Id, 1m, 25m, 380m)));
        await admin.RecordAsync(Request(supplierB.Id, DaysAgo(2), Line(flour.Id, 1m, 25m, 390m, brand: "Molino A")));
        await admin.PostAsJsonAsync($"/api/purchases/{cancelled.Id}/cancel", new CancelPurchaseRequest("error"));

        var history = await admin.GetFromJsonAsync<List<PriceHistoryEntry>>($"/api/ingredients/{flour.Id}/price-history");
        var missing = await admin.GetAsync($"/api/ingredients/{Guid.NewGuid()}/price-history");

        Assert.Equal([DaysAgo(2), DaysAgo(9)], history!.Select(h => h.PurchasedOn));
        Assert.Equal((supplierB.Name, "Molino A", 15.6m), (history[0].SupplierName, history[0].Brand, history[0].UnitCost));
        Assert.Equal((supplierA.Name, 16m, 50m), (history[1].SupplierName, history[1].UnitCost, history[1].BaseQuantity));
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Theory]
    [InlineData("POST", "/api/purchases/preview")]
    [InlineData("PATCH", "/api/purchases/0197a000-0000-7000-8000-000000000000")]
    [InlineData("POST", "/api/purchases/0197a000-0000-7000-8000-000000000000/cancel")]
    [InlineData("GET", "/api/ingredients/0197a000-0000-7000-8000-000000000000/price-history")]
    public async Task Cashier_cannot_correct_purchases_or_see_costs(string method, string path)
    {
        var cashier = await factory.LoggedInCashierAsync();

        var response = await cashier.SendAsync(new HttpRequestMessage(new HttpMethod(method), path)
        {
            Content = method == "GET" ? null : JsonContent.Create(new { }),
        });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }
}
