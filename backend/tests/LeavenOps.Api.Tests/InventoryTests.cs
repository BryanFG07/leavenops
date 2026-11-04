using System.Net;
using System.Net.Http.Json;
using LeavenOps.Api.Modules.Catalog;
using LeavenOps.Api.Modules.Inventory;
using LeavenOps.Api.Modules.Purchasing;
using LeavenOps.Api.Shared.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Npgsql;
using static LeavenOps.Api.Tests.PurchaseTestData;
using static LeavenOps.Api.Tests.TestClients;

namespace LeavenOps.Api.Tests;

// The opening count happens once per database, so these tests run against their own database.
// The scenario below is set up once: purchases before and after an opening count dated 20 days ago.
[Collection(ApiCollection.Name)]
public class InventoryTests(ApiFactory factory)
{
    private static readonly SemaphoreSlim SetupLock = new(1, 1);
    private static Scenario? _scenario;

    private sealed record Scenario(
        WebApplicationFactory<Program> App,
        Guid SupplierId,
        IngredientResponse Flour,
        IngredientResponse Sugar,
        IngredientResponse NeverBought,
        PurchaseResponse Before,
        PurchaseResponse AfterCapturedEarly,
        StockCountResponse Opening);

    private static readonly DateOnly OpeningDate = DaysAgo(20);

    private async Task<Scenario> ScenarioAsync()
    {
        await SetupLock.WaitAsync();
        try
        {
            if (_scenario is not null) return _scenario;

            var database = new NpgsqlConnectionStringBuilder(ApiFactory.ConnectionString) { Database = "leavenops_test_inventory" }.ConnectionString;
            await using (var reset = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
                .UseNpgsql(database).UseSnakeCaseNamingConvention().Options, TimeProvider.System))
            {
                await reset.Database.EnsureDeletedAsync();
            }
            NpgsqlConnection.ClearAllPools();

            var app = factory.WithWebHostBuilder(b => b.ConfigureAppConfiguration((_, c) =>
                c.AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:Default"] = database })));
            var admin = await AdminAsync(app);

            var supplier = await admin.CreateSupplierAsync();
            var flour = await admin.CreateIngredientAsync("Harina de trigo");
            var sugar = await admin.CreateIngredientAsync("Azúcar");
            var neverBought = await admin.CreateIngredientAsync("Huevo", Units.Piece.Id);
            var before = await admin.RecordAsync(Request(supplier.Id, DaysAgo(25), Line(flour.Id, 2m, 25m, 800m)));   // 16/kg
            var onTheDay = await admin.RecordAsync(Request(supplier.Id, OpeningDate, Line(sugar.Id, 1m, 10m, 250m)));  // 25/kg
            var afterCapturedEarly = await admin.RecordAsync(Request(supplier.Id, DaysAgo(15), Line(flour.Id, 1m, 25m, 475m))); // 19/kg

            var response = await admin.PostAsJsonAsync("/api/inventory/counts", new RecordCountRequest(Guid.NewGuid(),
                StockCountType.Opening, OpeningDate, "conteo de ejemplo",
                [new(flour.Id, 50m), new(sugar.Id, 10m), new(neverBought.Id, 30m)]));
            response.EnsureSuccessStatusCode();
            var opening = (await response.Content.ReadFromJsonAsync<StockCountResponse>())!;
            Assert.NotNull(onTheDay);

            return _scenario = new Scenario(app, supplier.Id, flour, sugar, neverBought, before, afterCapturedEarly, opening);
        }
        finally
        {
            SetupLock.Release();
        }
    }

    private static async Task<HttpClient> AdminAsync(WebApplicationFactory<Program> app)
    {
        var client = app.CreateClient();
        client.DefaultRequestHeaders.Add("X-LeavenOps-Client", "tests");
        var login = await client.PostAsJsonAsync("/api/auth/login",
            new Modules.Auth.LoginRequest(ApiFactory.AdminEmail, ApiFactory.AdminPassword));
        login.EnsureSuccessStatusCode();
        return client;
    }

    private static async Task<StockItemResponse> StockAsync(HttpClient admin, Guid ingredientId)
    {
        var inventory = await admin.GetFromJsonAsync<InventoryResponse>("/api/inventory");
        return inventory!.Items.Single(i => i.IngredientId == ingredientId);
    }

    private static Task<List<MovementResponse>?> MovementsAsync(HttpClient admin, Guid ingredientId) =>
        admin.GetFromJsonAsync<List<MovementResponse>>($"/api/inventory/{ingredientId}/movements");

    private static async Task<VerifyResponse> VerifyAsync(HttpClient admin) =>
        (await admin.GetFromJsonAsync<VerifyResponse>("/api/inventory/verify"))!;

    [Fact]
    public async Task Opening_count_starts_stock_and_enters_only_purchases_dated_after_it()
    {
        var s = await ScenarioAsync();
        var admin = await AdminAsync(s.App);

        var flour = await StockAsync(admin, s.Flour.Id);
        var sugar = await StockAsync(admin, s.Sugar.Id);
        var flourMovements = await MovementsAsync(admin, s.Flour.Id);
        var sugarMovements = await MovementsAsync(admin, s.Sugar.Id);

        // Flour: counted 50 kg at the cost known on the count date (16; the 19/kg purchase is dated after it)
        // plus that later 25 kg purchase, entered when the count was confirmed: (50 x 16 + 25 x 19) / 75 = 17.
        Assert.Equal(75m, flour.CurrentStock);
        Assert.Equal(17m, flour.AverageCost);
        Assert.Equal(16m, s.Opening.Items.Single(i => i.IngredientId == s.Flour.Id).UnitCost);
        Assert.Equal([MovementType.Purchase, MovementType.Opening], flourMovements!.Select(m => m.Type));
        Assert.Equal(s.AfterCapturedEarly.Folio, flourMovements[0].Reference);
        // Sugar: the purchase on the count date is already inside what was counted.
        Assert.Equal(10m, sugar.CurrentStock);
        Assert.Equal([MovementType.Opening], sugarMovements!.Select(m => m.Type));
        Assert.Equal(StockCountType.Opening, s.Opening.Type);
        Assert.True((await VerifyAsync(admin)).Ok);
    }

    [Fact]
    public async Task An_ingredient_never_bought_starts_without_cost()
    {
        var s = await ScenarioAsync();
        var admin = await AdminAsync(s.App);

        var eggs = await StockAsync(admin, s.NeverBought.Id);

        Assert.Equal(30m, eggs.CurrentStock);
        Assert.Null(eggs.AverageCost);
        Assert.False(eggs.HasCost);
        Assert.Equal(0m, eggs.StockValue);
    }

    [Fact]
    public async Task A_second_opening_count_is_rejected()
    {
        var s = await ScenarioAsync();
        var admin = await AdminAsync(s.App);

        var response = await admin.PostAsJsonAsync("/api/inventory/counts", new RecordCountRequest(Guid.NewGuid(),
            StockCountType.Opening, DaysAgo(1), null, [new(s.Flour.Id, 1m)]));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("opening_exists", (await response.Content.ReadFromJsonAsync<ErrorBody>())!.Error);
    }

    [Fact]
    public async Task New_purchases_enter_stock_and_cancelling_reverses_them()
    {
        var s = await ScenarioAsync();
        var admin = await AdminAsync(s.App);
        var butter = await admin.CreateIngredientAsync(Unique("Mantequilla"));
        var packaging = await admin.CreateIngredientAsync(Unique("Bolsa"), category: IngredientCategory.Packaging);
        await admin.PutAsJsonAsync($"/api/ingredients/{packaging.Id}",
            new IngredientRequest(packaging.Name, packaging.Category, Units.Kilogram.Id, false, null, null));

        var first = await admin.RecordAsync(Request(s.SupplierId, DaysAgo(3), Line(butter.Id, 2m, 1m, 200m), Line(packaging.Id, 1m, 1m, 50m)));
        var second = await admin.RecordAsync(Request(s.SupplierId, DaysAgo(2), Line(butter.Id, 2m, 1m, 240m)));
        var afterBoth = await StockAsync(admin, butter.Id);
        await admin.PostAsJsonAsync($"/api/purchases/{second.Id}/cancel", new CancelPurchaseRequest("ticket duplicado"));
        var afterCancel = await StockAsync(admin, butter.Id);
        var movements = await MovementsAsync(admin, butter.Id);
        var inventory = await admin.GetFromJsonAsync<InventoryResponse>("/api/inventory");

        Assert.Equal((4m, 110m), (afterBoth.CurrentStock, afterBoth.AverageCost));
        Assert.Equal((2m, 100m), (afterCancel.CurrentStock, afterCancel.AverageCost));
        Assert.Equal([MovementType.Reversal, MovementType.Purchase, MovementType.Purchase], movements!.Select(m => m.Type));
        Assert.Equal(-2m, movements[0].Quantity);
        Assert.Equal(120m, movements[0].UnitCost);
        Assert.True(movements[1].IsReversed);
        Assert.DoesNotContain(inventory!.Items, i => i.IngredientId == packaging.Id);
        Assert.NotNull(first);
        Assert.True((await VerifyAsync(admin)).Ok);
    }

    [Fact]
    public async Task Periodic_count_records_consumption_at_the_average_cost()
    {
        var s = await ScenarioAsync();
        var admin = await AdminAsync(s.App);
        var cocoa = await admin.CreateIngredientAsync(Unique("Cocoa"));
        await admin.RecordAsync(Request(s.SupplierId, DaysAgo(4), Line(cocoa.Id, 10m, 1m, 900m)));   // 10 kg at 90

        var response = await admin.PostAsJsonAsync("/api/inventory/counts", new RecordCountRequest(Guid.NewGuid(),
            StockCountType.Periodic, DaysAgo(0), null, [new(cocoa.Id, 7m)]));
        var count = await response.Content.ReadFromJsonAsync<StockCountResponse>();
        var stock = await StockAsync(admin, cocoa.Id);
        var movements = await MovementsAsync(admin, cocoa.Id);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var item = Assert.Single(count!.Items);
        Assert.Equal((10m, 7m, -3m, 90m), (item.ExpectedQuantity, item.CountedQuantity, item.Difference, item.UnitCost));
        Assert.Equal((7m, 90m, 630m), (stock.CurrentStock, stock.AverageCost, stock.StockValue));
        Assert.Equal((MovementType.CountConsumption, -3m, -270m), (movements![0].Type, movements[0].Quantity, movements[0].TotalCost));
    }

    [Fact]
    public async Task Same_count_sent_twice_is_saved_once()
    {
        var s = await ScenarioAsync();
        var admin = await AdminAsync(s.App);
        var salt = await admin.CreateIngredientAsync(Unique("Sal"));
        await admin.RecordAsync(Request(s.SupplierId, DaysAgo(4), Line(salt.Id, 5m, 1m, 50m)));
        var request = new RecordCountRequest(Guid.NewGuid(), StockCountType.Periodic, DaysAgo(0), null, [new(salt.Id, 4m)]);

        var first = await admin.PostAsJsonAsync("/api/inventory/counts", request);
        var retry = await admin.PostAsJsonAsync("/api/inventory/counts", request);
        var stock = await StockAsync(admin, salt.Id);

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal((await first.Content.ReadFromJsonAsync<StockCountResponse>())!.Id,
            (await retry.Content.ReadFromJsonAsync<StockCountResponse>())!.Id);
        Assert.Equal(4m, stock.CurrentStock);
    }

    [Fact]
    public async Task Waste_and_adjustments_need_a_reason_and_reverse_once()
    {
        var s = await ScenarioAsync();
        var admin = await AdminAsync(s.App);
        var vanilla = await admin.CreateIngredientAsync(Unique("Vainilla"), Units.Liter.Id);
        await admin.RecordAsync(Request(s.SupplierId, DaysAgo(4), Line(vanilla.Id, 2m, 1m, 120m, Units.Liter.Id, "Botella")));

        var noReason = await admin.PostAsJsonAsync("/api/inventory/movements",
            new ManualMovementRequest(vanilla.Id, MovementType.Waste, 0.5m, " ", null));
        var waste = await admin.PostAsJsonAsync("/api/inventory/movements",
            new ManualMovementRequest(vanilla.Id, MovementType.Waste, 0.5m, "se derramó", null));
        var wasteBody = await waste.Content.ReadFromJsonAsync<MovementResponse>();
        var adjustment = await admin.PostAsJsonAsync("/api/inventory/movements",
            new ManualMovementRequest(vanilla.Id, MovementType.Adjustment, 0.25m, "botella encontrada", null));
        var afterManual = await StockAsync(admin, vanilla.Id);
        var reverse = await admin.PostAsJsonAsync($"/api/inventory/movements/{wasteBody!.Id}/reverse", new ReverseMovementRequest("no se derramó"));
        var reverseAgain = await admin.PostAsJsonAsync($"/api/inventory/movements/{wasteBody.Id}/reverse", new ReverseMovementRequest("otra vez"));
        var afterReverse = await StockAsync(admin, vanilla.Id);
        var purchaseMovement = (await MovementsAsync(admin, vanilla.Id))!.Single(m => m.Type == MovementType.Purchase);
        var reversePurchase = await admin.PostAsJsonAsync($"/api/inventory/movements/{purchaseMovement.Id}/reverse", new ReverseMovementRequest("x"));

        Assert.Equal(["required"], (await noReason.Content.ReadFromJsonAsync<ValidationBody>())!.Errors["reason"]);
        Assert.Equal((-0.5m, 60m, -30m), (wasteBody.Quantity, wasteBody.UnitCost, wasteBody.TotalCost));
        Assert.Equal(HttpStatusCode.Created, adjustment.StatusCode);
        Assert.Equal(1.75m, afterManual.CurrentStock);
        Assert.Equal(HttpStatusCode.Created, reverse.StatusCode);
        Assert.Equal("already_reversed", (await reverseAgain.Content.ReadFromJsonAsync<ErrorBody>())!.Error);
        Assert.Equal((2.25m, 60m), (afterReverse.CurrentStock, afterReverse.AverageCost));
        Assert.Equal("not_reversible", (await reversePurchase.Content.ReadFromJsonAsync<ErrorBody>())!.Error);
        Assert.True((await VerifyAsync(admin)).Ok);
    }

    [Fact]
    public async Task Reversing_waste_of_an_ingredient_without_cost_keeps_it_without_cost()
    {
        var s = await ScenarioAsync();
        var admin = await AdminAsync(s.App);
        var waste = await admin.PostAsJsonAsync("/api/inventory/movements",
            new ManualMovementRequest(s.NeverBought.Id, MovementType.Waste, 2m, "se rompieron", null));
        var wasteBody = await waste.Content.ReadFromJsonAsync<MovementResponse>();

        await admin.PostAsJsonAsync($"/api/inventory/movements/{wasteBody!.Id}/reverse", new ReverseMovementRequest("error de captura"));
        var eggs = await StockAsync(admin, s.NeverBought.Id);

        Assert.Equal(30m, eggs.CurrentStock);
        Assert.Null(eggs.AverageCost);
        Assert.False(eggs.HasCost);
    }

    [Fact]
    public async Task An_ingredient_with_stock_cannot_stop_being_stockable()
    {
        var s = await ScenarioAsync();
        var admin = await AdminAsync(s.App);

        var response = await admin.PutAsJsonAsync($"/api/ingredients/{s.Sugar.Id}",
            new IngredientRequest(s.Sugar.Name, s.Sugar.Category, Units.Kilogram.Id, false, null, null));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("has_stock", (await response.Content.ReadFromJsonAsync<ErrorBody>())!.Error);
    }

    [Fact]
    public async Task Stock_below_zero_is_flagged_for_review()
    {
        var s = await ScenarioAsync();
        var admin = await AdminAsync(s.App);
        var yeast = await admin.CreateIngredientAsync(Unique("Levadura"));
        await admin.PutAsJsonAsync($"/api/ingredients/{yeast.Id}",
            new IngredientRequest(yeast.Name, yeast.Category, Units.Kilogram.Id, null, 2m, null));
        await admin.RecordAsync(Request(s.SupplierId, DaysAgo(4), Line(yeast.Id, 1m, 1m, 150m)));

        await admin.PostAsJsonAsync("/api/inventory/movements", new ManualMovementRequest(yeast.Id, MovementType.Waste, 1.5m, "caducó", null));
        var stock = await StockAsync(admin, yeast.Id);

        Assert.Equal(-0.5m, stock.CurrentStock);
        Assert.True(stock.NeedsReview);
        Assert.True(stock.BelowMinimum);
        Assert.Equal(0m, stock.StockValue);
    }

    [Fact]
    public async Task Count_validation_errors()
    {
        var s = await ScenarioAsync();
        var admin = await AdminAsync(s.App);

        var response = await admin.PostAsJsonAsync("/api/inventory/counts", new RecordCountRequest(Guid.NewGuid(),
            StockCountType.Periodic, DaysAgo(-1), null, [new(s.Flour.Id, -1m), new(s.Flour.Id, 1m), new(Guid.NewGuid(), 1m)]));
        var backdated = await admin.PostAsJsonAsync("/api/inventory/counts", new RecordCountRequest(Guid.NewGuid(),
            StockCountType.Periodic, DaysAgo(2), null, [new(s.Flour.Id, 1m)]));
        var body = await response.Content.ReadFromJsonAsync<ValidationBody>();

        Assert.Equal(["future_date"], body!.Errors["countedOn"]);
        Assert.Equal(["must_not_be_negative"], body.Errors["items[0].countedQuantity"]);
        Assert.Equal(["duplicate"], body.Errors["items[1].ingredientId"]);
        Assert.Equal(["not_found"], body.Errors["items[2].ingredientId"]);
        Assert.Equal(["must_be_today"], (await backdated.Content.ReadFromJsonAsync<ValidationBody>())!.Errors["countedOn"]);
    }

    [Fact]
    public async Task Without_an_opening_count_purchases_do_not_move_stock()
    {
        // The shared test database never gets an opening count.
        var admin = await factory.LoggedInAdminAsync();
        var supplier = await admin.CreateSupplierAsync();
        var flour = await admin.CreateIngredientAsync();
        await admin.RecordAsync(Request(supplier.Id, DaysAgo(1), Line(flour.Id, 1m, 25m, 400m)));

        var inventory = await admin.GetFromJsonAsync<InventoryResponse>("/api/inventory");
        var waste = await admin.PostAsJsonAsync("/api/inventory/movements",
            new ManualMovementRequest(flour.Id, MovementType.Waste, 1m, "prueba", null));
        var periodic = await admin.PostAsJsonAsync("/api/inventory/counts",
            new RecordCountRequest(Guid.NewGuid(), StockCountType.Periodic, DaysAgo(0), null, [new(flour.Id, 1m)]));

        Assert.False(inventory!.HasOpeningCount);
        Assert.Equal(0m, inventory.Items.Single(i => i.IngredientId == flour.Id).CurrentStock);
        Assert.Equal("opening_required", (await waste.Content.ReadFromJsonAsync<ErrorBody>())!.Error);
        Assert.Equal("opening_required", (await periodic.Content.ReadFromJsonAsync<ErrorBody>())!.Error);
    }

    [Theory]
    [InlineData("GET", "/api/inventory")]
    [InlineData("GET", "/api/inventory/counts")]
    [InlineData("POST", "/api/inventory/counts")]
    [InlineData("POST", "/api/inventory/movements")]
    [InlineData("GET", "/api/inventory/verify")]
    public async Task Cashier_cannot_use_inventory(string method, string path)
    {
        var cashier = await factory.LoggedInCashierAsync();

        var response = await cashier.SendAsync(new HttpRequestMessage(new HttpMethod(method), path)
        {
            Content = method == "GET" ? null : JsonContent.Create(new { }),
        });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }
}
