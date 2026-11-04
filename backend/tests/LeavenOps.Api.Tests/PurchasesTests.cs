using System.Net;
using System.Net.Http.Json;
using LeavenOps.Api.Modules.Catalog;
using LeavenOps.Api.Modules.Purchasing;
using static LeavenOps.Api.Tests.PurchaseTestData;
using static LeavenOps.Api.Tests.TestClients;

namespace LeavenOps.Api.Tests;

[Collection(ApiCollection.Name)]
public class PurchasesTests(ApiFactory factory)
{
    [Fact]
    public async Task Recording_a_purchase_calculates_lines_total_folio_and_last_cost()
    {
        var admin = await factory.LoggedInAdminAsync();
        var supplier = await admin.CreateSupplierAsync();
        var flour = await admin.CreateIngredientAsync();
        var yeast = await admin.CreateIngredientAsync(Unique("Levadura"));
        var request = Request(supplier.Id, DaysAgo(2),
            Line(flour.Id, 2m, 25m, 800m, brand: "Selecta"),
            Line(yeast.Id, 5m, 450m, 350m, Units.Gram.Id, "Bolsa")) with { Total = 1m, Notes = " ticket 123 " };

        var first = await admin.PostAsJsonAsync("/api/purchases", request);
        var purchase = await first.Content.ReadFromJsonAsync<PurchaseResponse>();
        var second = await admin.RecordAsync(Request(supplier.Id, DaysAgo(1), Line(flour.Id, 1m, 25m, 410m)));
        var flourAfter = await admin.GetFromJsonAsync<IngredientResponse>($"/api/ingredients/{flour.Id}");

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(1150m, purchase!.Total);
        Assert.Equal(PurchaseStatus.Confirmed, purchase.Status);
        Assert.Equal("ticket 123", purchase.Notes);
        Assert.Equal("Admin", purchase.CreatedByName);
        Assert.Equal($"C-{purchase.Number:D6}", purchase.Folio);
        Assert.Equal(purchase.Number + 1, second.Number);
        Assert.Equal(7, purchase.Id.Version);

        var flourLine = purchase.Items[0];
        Assert.Equal((1, 50m, 16m, 400m, "Selecta", "kg"),
            (flourLine.LineNumber, flourLine.BaseQuantity, flourLine.UnitCost, flourLine.PackagePrice, flourLine.Brand, flourLine.BaseUnitCode));
        var yeastLine = purchase.Items[1];
        Assert.Equal((2, 2.25m, 155.555556m, "g"), (yeastLine.LineNumber, yeastLine.BaseQuantity, yeastLine.UnitCost, yeastLine.UnitCode));

        Assert.Equal(16.4m, flourAfter!.LastUnitCost);
        Assert.Equal(DaysAgo(1), flourAfter.LastPurchasedOn);
    }

    [Fact]
    public async Task Last_cost_comes_from_the_latest_purchase_date_not_the_latest_capture()
    {
        var admin = await factory.LoggedInAdminAsync();
        var supplier = await admin.CreateSupplierAsync();
        var flour = await admin.CreateIngredientAsync();

        await admin.RecordAsync(Request(supplier.Id, DaysAgo(1), Line(flour.Id, 1m, 25m, 400m)));
        await admin.RecordAsync(Request(supplier.Id, DaysAgo(5), Line(flour.Id, 1m, 25m, 300m)));
        var after = await admin.GetFromJsonAsync<IngredientResponse>($"/api/ingredients/{flour.Id}");

        Assert.Equal(16m, after!.LastUnitCost);
        Assert.Equal(DaysAgo(1), after.LastPurchasedOn);
    }

    [Fact]
    public async Task Same_idempotency_key_saves_only_once()
    {
        var admin = await factory.LoggedInAdminAsync();
        var supplier = await admin.CreateSupplierAsync();
        var flour = await admin.CreateIngredientAsync();
        var request = Request(supplier.Id, DaysAgo(1), Line(flour.Id, 1m, 25m, 400m));

        var first = await admin.PostAsJsonAsync("/api/purchases", request);
        var retry = await admin.PostAsJsonAsync("/api/purchases", request);
        var firstBody = await first.Content.ReadFromJsonAsync<PurchaseResponse>();
        var retryBody = await retry.Content.ReadFromJsonAsync<PurchaseResponse>();
        var list = await admin.GetFromJsonAsync<PurchaseListResponse>($"/api/purchases?supplierId={supplier.Id}");

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        Assert.Equal(firstBody!.Id, retryBody!.Id);
        Assert.Equal(1, list!.TotalCount);
    }

    [Fact]
    public async Task A_saved_package_fills_the_line()
    {
        var admin = await factory.LoggedInAdminAsync();
        var supplier = await admin.CreateSupplierAsync();
        var flour = await admin.CreateIngredientAsync();
        var created = await admin.PostAsJsonAsync("/api/packages",
            new PackageRequest(flour.Id, "Costal", "Selecta", 25m, Units.Kilogram.Id, false));
        var package = await created.Content.ReadFromJsonAsync<PackageResponse>();

        var purchase = await admin.RecordAsync(Request(supplier.Id, DaysAgo(1),
            new PurchaseLineRequest(flour.Id, package!.Id, null, null, null, null, null, 2m, 800m)));
        await admin.PutAsJsonAsync($"/api/packages/{package.Id}", new PackageRequest(null, "Costal", null, 20m, Units.Kilogram.Id, false));
        var reloaded = await admin.GetFromJsonAsync<PurchaseResponse>($"/api/purchases/{purchase.Id}");

        var line = Assert.Single(reloaded!.Items);
        Assert.Equal((package.Id, "Costal", "Selecta", 25m, 50m), (line.PackageId, line.PackageName, line.Brand, line.PackageSize, line.BaseQuantity));
    }

    [Fact]
    public async Task Bulk_lines_default_the_package_name_and_size()
    {
        var admin = await factory.LoggedInAdminAsync();
        var supplier = await admin.CreateSupplierAsync();
        var piloncillo = await admin.CreateIngredientAsync(Unique("Piloncillo"));

        var purchase = await admin.RecordAsync(Request(supplier.Id, DaysAgo(1),
            new PurchaseLineRequest(piloncillo.Id, null, null, null, null, Units.Kilogram.Id, true, 2.5m, 125m)));

        var line = Assert.Single(purchase.Items);
        Assert.Equal(("A granel", 1m, true, 2.5m, 50m), (line.PackageName, line.PackageSize, line.IsBulk, line.BaseQuantity, line.UnitCost));
    }

    [Fact]
    public async Task Invalid_purchase_returns_field_errors()
    {
        var admin = await factory.LoggedInAdminAsync();
        var supplier = await admin.CreateSupplierAsync();
        await admin.PatchAsJsonAsync($"/api/suppliers/{supplier.Id}/active", new SetActiveRequest(false));
        var flour = await admin.CreateIngredientAsync();

        var response = await admin.PostAsJsonAsync("/api/purchases", new RecordPurchaseRequest(
            Guid.NewGuid(), DaysAgo(-2), supplier.Id, "credit", null,
            [Line(flour.Id, 1m, 1m, 10m, Units.Liter.Id), Line(flour.Id, 0m, 25m, 0m), Line(Guid.NewGuid(), 1m, 1m, 1m)]));
        var body = await response.Content.ReadFromJsonAsync<ValidationBody>();

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(["future_date"], body!.Errors["purchasedOn"]);
        Assert.Equal(["inactive"], body.Errors["supplierId"]);
        Assert.Equal(["invalid_payment_method"], body.Errors["paymentMethod"]);
        Assert.Equal(["incompatible_unit"], body.Errors["items[0].unitId"]);
        Assert.Equal(["must_be_positive"], body.Errors["items[1].packageCount"]);
        Assert.Equal(["must_be_positive"], body.Errors["items[1].amount"]);
        Assert.Equal(["not_found"], body.Errors["items[2].ingredientId"]);
    }

    [Fact]
    public async Task Purchase_needs_lines_a_recent_date_and_an_idempotency_key()
    {
        var admin = await factory.LoggedInAdminAsync();
        var supplier = await admin.CreateSupplierAsync();

        var response = await admin.PostAsJsonAsync("/api/purchases",
            new RecordPurchaseRequest(null, DaysAgo(400), supplier.Id, PaymentMethod.Transfer, null, []));
        var body = await response.Content.ReadFromJsonAsync<ValidationBody>();

        Assert.Equal(["required"], body!.Errors["idempotencyKey"]);
        Assert.Equal(["too_old"], body.Errors["purchasedOn"]);
        Assert.Equal(["required"], body.Errors["items"]);
    }

    [Fact]
    public async Task List_filters_and_sums_the_period()
    {
        var admin = await factory.LoggedInAdminAsync();
        var supplier = await admin.CreateSupplierAsync();
        var flour = await admin.CreateIngredientAsync();
        var sugar = await admin.CreateIngredientAsync(Unique("Azúcar"));
        await admin.RecordAsync(Request(supplier.Id, DaysAgo(10), Line(flour.Id, 1m, 25m, 400m)));
        await admin.RecordAsync(Request(supplier.Id, DaysAgo(3), Line(flour.Id, 1m, 25m, 410m), Line(sugar.Id, 1m, 1m, 30m)));
        await admin.RecordAsync(Request(supplier.Id, DaysAgo(2), Line(sugar.Id, 2m, 1m, 60m)));

        var lastWeek = await admin.GetFromJsonAsync<PurchaseListResponse>(
            $"/api/purchases?supplierId={supplier.Id}&from={DaysAgo(7):yyyy-MM-dd}&to={DaysAgo(0):yyyy-MM-dd}");
        var withFlour = await admin.GetFromJsonAsync<PurchaseListResponse>($"/api/purchases?supplierId={supplier.Id}&ingredientId={flour.Id}");
        var paged = await admin.GetFromJsonAsync<PurchaseListResponse>($"/api/purchases?supplierId={supplier.Id}&pageSize=2&page=2");

        Assert.Equal(2, lastWeek!.TotalCount);
        Assert.Equal(500m, lastWeek.PeriodTotal);
        Assert.Equal([DaysAgo(2), DaysAgo(3)], lastWeek.Items.Select(i => i.PurchasedOn));
        Assert.Equal(2, lastWeek.Items[1].ItemCount);
        Assert.Equal(supplier.Name, lastWeek.Items[0].SupplierName);
        Assert.Equal(2, withFlour!.TotalCount);
        Assert.Equal(DaysAgo(10), Assert.Single(paged!.Items).PurchasedOn);
        Assert.Equal(900m, paged.PeriodTotal);
    }

    [Fact]
    public async Task Base_unit_cannot_change_after_a_purchase()
    {
        var admin = await factory.LoggedInAdminAsync();
        var supplier = await admin.CreateSupplierAsync();
        var flour = await admin.CreateIngredientAsync();
        await admin.RecordAsync(Request(supplier.Id, DaysAgo(1), Line(flour.Id, 1m, 25m, 400m)));

        var response = await admin.PutAsJsonAsync($"/api/ingredients/{flour.Id}",
            new IngredientRequest(flour.Name, flour.Category, Units.Liter.Id, null, null, null));
        var body = await response.Content.ReadFromJsonAsync<ErrorBody>();

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("base_unit_locked", body!.Error);
    }

    [Fact]
    public async Task Empty_form_fields_become_field_errors()
    {
        var admin = await factory.LoggedInAdminAsync();

        var response = await admin.PostAsync("/api/purchases", JsonContent.Create(new
        {
            idempotencyKey = Guid.NewGuid(),
            purchasedOn = "",
            supplierId = "",
            paymentMethod = "cash",
            items = new[] { new { ingredientId = "", packageId = "", unitId = "", packageSize = "", packageCount = "", amount = "" } },
        }));
        var body = await response.Content.ReadFromJsonAsync<ValidationBody>();

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(["required"], body!.Errors["purchasedOn"]);
        Assert.Equal(["required"], body.Errors["supplierId"]);
        Assert.Equal(["required"], body.Errors["items[0].ingredientId"]);
        Assert.Equal(["required"], body.Errors["items[0].amount"]);
        Assert.Equal(["required"], body.Errors["items[0].packageCount"]);
    }

    [Fact]
    public async Task A_decimal_comma_is_rejected_instead_of_read_as_thousands()
    {
        var admin = await factory.LoggedInAdminAsync();
        var supplier = await admin.CreateSupplierAsync();
        var flour = await admin.CreateIngredientAsync();

        var response = await admin.PostAsync("/api/purchases", JsonContent.Create(new
        {
            idempotencyKey = Guid.NewGuid(),
            purchasedOn = DaysAgo(1),
            supplierId = supplier.Id,
            paymentMethod = "cash",
            items = new[] { new { ingredientId = flour.Id, unitId = Units.Kilogram.Id, isBulk = true, packageCount = "2,5", amount = "125" } },
        }));
        var body = await response.Content.ReadFromJsonAsync<ValidationBody>();
        var list = await admin.GetFromJsonAsync<PurchaseListResponse>($"/api/purchases?supplierId={supplier.Id}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(["invalid_value"], body!.Errors["items[0].packageCount"]);
        Assert.Equal(0, list!.TotalCount);
    }

    [Fact]
    public async Task Out_of_range_quantities_and_amounts_are_field_errors()
    {
        var admin = await factory.LoggedInAdminAsync();
        var supplier = await admin.CreateSupplierAsync();
        var flour = await admin.CreateIngredientAsync();
        var created = await admin.PostAsJsonAsync("/api/packages",
            new PackageRequest(flour.Id, "Bolsa", null, 1m, Units.Kilogram.Id, false));
        var package = await created.Content.ReadFromJsonAsync<PackageResponse>();
        await admin.PatchAsJsonAsync($"/api/packages/{package!.Id}/active", new SetActiveRequest(false));

        var response = await admin.PostAsJsonAsync("/api/purchases", Request(supplier.Id, DaysAgo(1),
            Line(flour.Id, 0.0000004m, 25m, 10m),
            Line(flour.Id, 1m, 25m, 50_000_000m),
            Line(flour.Id, 1m, 0.5m, 10m, Units.Gram.Id),
            new PurchaseLineRequest(flour.Id, package.Id, null, null, null, null, null, 1m, 10m)));
        var body = await response.Content.ReadFromJsonAsync<ValidationBody>();

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(["must_be_positive"], body!.Errors["items[0].packageCount"]);
        Assert.Equal(["too_large"], body.Errors["items[1].amount"]);
        Assert.Equal(["too_small"], body.Errors["items[2].packageCount"]);
        Assert.Equal(["inactive"], body.Errors["items[3].packageId"]);
    }

    [Fact]
    public async Task Unknown_purchase_is_not_found()
    {
        var admin = await factory.LoggedInAdminAsync();

        var response = await admin.GetAsync($"/api/purchases/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("GET", "/api/purchases")]
    [InlineData("POST", "/api/purchases")]
    [InlineData("GET", "/api/purchases/0197a000-0000-7000-8000-000000000000")]
    public async Task Cashier_cannot_use_purchases(string method, string path)
    {
        var cashier = await factory.LoggedInCashierAsync();

        var response = await cashier.SendAsync(new HttpRequestMessage(new HttpMethod(method), path)
        {
            Content = method == "GET" ? null : JsonContent.Create(new { }),
        });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }
}
