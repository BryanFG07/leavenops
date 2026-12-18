using System.Net;
using System.Net.Http.Json;
using LeavenOps.Api.Modules.Auth;
using LeavenOps.Api.Modules.Catalog;
using LeavenOps.Api.Modules.Inventory;
using LeavenOps.Api.Modules.Production;
using LeavenOps.Api.Modules.Recipes;
using LeavenOps.Api.Modules.Sales;
using LeavenOps.Api.Shared.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Npgsql;
using static LeavenOps.Api.Tests.PurchaseTestData;
using static LeavenOps.Api.Tests.SalesTestData;

namespace LeavenOps.Api.Tests;

// Ingredients only move once there is an opening count, which happens once per database, so most of these
// tests run against their own database with an opening count 30 days ago. Quantities and costs are example
// data, not real recipes of the business.
[Collection(ApiCollection.Name)]
public class RecipeConsumptionTests(ApiFactory factory)
{
    private static readonly SemaphoreSlim SetupLock = new(1, 1);
    private static Scenario? _scenario;

    private sealed record Scenario(WebApplicationFactory<Program> App, Guid SupplierId, string CashierEmail);

    private const string CashierPassword = "Cajero123!";

    private async Task<Scenario> ScenarioAsync()
    {
        await SetupLock.WaitAsync();
        try
        {
            if (_scenario is not null) return _scenario;

            var app = await IsolatedAppAsync("leavenops_test_recipes");
            var admin = await LoginAsync(app, ApiFactory.AdminEmail, ApiFactory.AdminPassword);
            var supplier = await admin.CreateSupplierAsync();
            var counted = await admin.CreateIngredientAsync("Sal");
            var opening = await admin.PostAsJsonAsync("/api/inventory/counts", new RecordCountRequest(Guid.NewGuid(),
                StockCountType.Opening, DaysAgo(30), "conteo de ejemplo", [new(counted.Id, 1m)]));
            opening.EnsureSuccessStatusCode();

            var email = $"cashier-{Guid.NewGuid():N}@test.local";
            (await admin.PostAsJsonAsync("/api/users", new CreateUserRequest("Cajero", email, CashierPassword, UserRole.Cashier)))
                .EnsureSuccessStatusCode();

            return _scenario = new Scenario(app, supplier.Id, email);
        }
        finally
        {
            SetupLock.Release();
        }
    }

    // A fresh database of its own, for tests that need (or must not yet have) an opening count.
    private async Task<WebApplicationFactory<Program>> IsolatedAppAsync(string name)
    {
        var database = new NpgsqlConnectionStringBuilder(ApiFactory.ConnectionString) { Database = name }.ConnectionString;
        await using (var reset = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(database).UseSnakeCaseNamingConvention().Options, TimeProvider.System))
        {
            await reset.Database.EnsureDeletedAsync();
        }
        NpgsqlConnection.ClearAllPools();
        return factory.WithWebHostBuilder(b => b.ConfigureAppConfiguration((_, c) =>
            c.AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:Default"] = database })));
    }

    private static async Task<HttpClient> LoginAsync(WebApplicationFactory<Program> app, string email, string password)
    {
        var client = app.CreateClient();
        client.DefaultRequestHeaders.Add("X-LeavenOps-Client", "tests");
        (await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, password))).EnsureSuccessStatusCode();
        return client;
    }

    private sealed record Bakery(HttpClient Admin, HttpClient Cashier, IngredientResponse Flour, IngredientResponse Milk,
        IngredientResponse Eggs, ProductResponse Concha);

    // Flour 10 kg at $20, milk 2 L at $30 and 30 eggs at $3, bought today; a concha recipe that yields 80 with
    // 5000 g of flour, 500 ml of milk and 10 eggs.
    private async Task<Bakery> BakeryAsync()
    {
        var s = await ScenarioAsync();
        var admin = await LoginAsync(s.App, ApiFactory.AdminEmail, ApiFactory.AdminPassword);
        var cashier = await LoginAsync(s.App, s.CashierEmail, CashierPassword);
        var flour = await admin.CreateIngredientAsync();
        var milk = await admin.CreateIngredientAsync(baseUnitId: Units.Liter.Id);
        var eggs = await admin.CreateIngredientAsync(baseUnitId: Units.Piece.Id);
        await admin.RecordAsync(Request(s.SupplierId, DaysAgo(0),
            Line(flour.Id, 1m, 10m, 200m), Line(milk.Id, 1m, 2m, 60m, Units.Liter.Id), Line(eggs.Id, 1m, 30m, 90m, Units.Piece.Id)));
        var concha = await TrackedProductAsync(admin);
        await SaveRecipeAsync(admin, concha.Id, 80,
            new RecipeItemRequest(flour.Id, 5000m, Units.Gram.Id), new RecipeItemRequest(milk.Id, 500m, Units.Milliliter.Id), new RecipeItemRequest(eggs.Id, 10m, Units.Piece.Id));
        return new Bakery(admin, cashier, flour, milk, eggs, concha);
    }

    private static async Task<ProductResponse> TrackedProductAsync(HttpClient admin)
    {
        var product = await admin.CreateProductAsync(14m);
        var response = await admin.PatchAsJsonAsync($"/api/products/{product.Id}/stock-tracking", new StockTrackingRequest(true));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ProductResponse>())!;
    }

    private static async Task<RecipeResponse> SaveRecipeAsync(HttpClient admin, Guid productId, int yieldPieces, params RecipeItemRequest[] items)
    {
        var response = await admin.PutAsJsonAsync($"/api/products/{productId}/recipe", new SaveRecipeRequest(yieldPieces, null, items.ToList()));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<RecipeResponse>())!;
    }

    private static async Task<ProductMovementResponse> ProduceAsync(HttpClient client, Guid productId, int quantity)
    {
        var response = await client.PostAsJsonAsync("/api/product-movements/production",
            new RecordProductionRequest(Guid.NewGuid(), [new ProductionLineRequest(productId, quantity)]));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<List<ProductMovementResponse>>())!.Single();
    }

    private static async Task<decimal> StockOfAsync(HttpClient admin, Guid ingredientId)
    {
        var inventory = await admin.GetFromJsonAsync<InventoryResponse>("/api/inventory");
        return inventory!.Items.Single(i => i.IngredientId == ingredientId).CurrentStock;
    }

    private static async Task AssertLedgersAgreeAsync(HttpClient admin)
    {
        Assert.True((await admin.GetFromJsonAsync<VerifyResponse>("/api/inventory/verify"))!.Ok);
        Assert.True((await admin.GetFromJsonAsync<ProductStockVerifyResponse>("/api/product-stock/verify"))!.Ok);
    }

    [Fact]
    public async Task Producing_takes_the_recipe_ingredients_in_proportion_and_keeps_its_version_and_cost()
    {
        var b = await BakeryAsync();

        var production = await ProduceAsync(b.Admin, b.Concha.Id, 40);
        var movements = await b.Admin.GetFromJsonAsync<List<MovementResponse>>($"/api/inventory/{b.Flour.Id}/movements");

        // Half a batch: 2.5 kg × 20 + 0.25 L × 30 + 5 × 3 = 72.50.
        Assert.Equal((1, 72.5m), (production.RecipeVersion, production.IngredientsCost));
        Assert.Null(production.ShortIngredients);
        Assert.Equal((7.5m, 1.75m, 25m),
            (await StockOfAsync(b.Admin, b.Flour.Id), await StockOfAsync(b.Admin, b.Milk.Id), await StockOfAsync(b.Admin, b.Eggs.Id)));
        var exit = movements!.First();
        Assert.Equal((MovementType.Production, -2.5m, 20m, MovementSource.ProductMovement, production.Id),
            (exit.Type, exit.Quantity, exit.UnitCost, exit.SourceType, exit.SourceId));
        Assert.Equal($"{b.Concha.Name} ×40", exit.Reference);
        await AssertLedgersAgreeAsync(b.Admin);
    }

    [Fact]
    public async Task Reversing_a_production_gives_the_ingredients_back_and_the_cashier_never_sees_the_cost()
    {
        var b = await BakeryAsync();

        var production = await ProduceAsync(b.Cashier, b.Concha.Id, 80);
        var reversal = await b.Cashier.PostAsJsonAsync($"/api/product-movements/{production.Id}/reverse", new ReverseProductMovementRequest(null));
        var day = await b.Cashier.GetFromJsonAsync<List<ProductMovementResponse>>("/api/product-movements");
        var movements = await b.Admin.GetFromJsonAsync<List<MovementResponse>>($"/api/inventory/{b.Milk.Id}/movements");

        Assert.Equal((1, (decimal?)null), (production.RecipeVersion, production.IngredientsCost));
        Assert.Equal(HttpStatusCode.Created, reversal.StatusCode);
        Assert.All(day!, m => Assert.Null(m.IngredientsCost));
        Assert.Equal((10m, 2m, 30m),
            (await StockOfAsync(b.Admin, b.Flour.Id), await StockOfAsync(b.Admin, b.Milk.Id), await StockOfAsync(b.Admin, b.Eggs.Id)));
        Assert.Equal([MovementType.Reversal, MovementType.Production, MovementType.Purchase], movements!.Select(m => m.Type));
        Assert.True(movements![1].IsReversed);
        Assert.Equal(30m, movements[0].UnitCost);
        await AssertLedgersAgreeAsync(b.Admin);
    }

    [Fact]
    public async Task Running_out_only_warns_and_an_ingredient_without_stock_is_costed_but_not_moved()
    {
        var b = await BakeryAsync();
        var bag = (await (await b.Admin.PostAsJsonAsync("/api/ingredients",
            new IngredientRequest(Unique("Bolsa"), IngredientCategory.Packaging, Units.Piece.Id, false, null, null)))
            .Content.ReadFromJsonAsync<IngredientResponse>())!;
        await b.Admin.RecordAsync(Request((await ScenarioAsync()).SupplierId, DaysAgo(0), Line(bag.Id, 1m, 100m, 50m, Units.Piece.Id)));
        var bigBread = await TrackedProductAsync(b.Admin);
        await SaveRecipeAsync(b.Admin, bigBread.Id, 1, new RecipeItemRequest(b.Flour.Id, 3m, Units.Kilogram.Id), new RecipeItemRequest(bag.Id, 1m, Units.Piece.Id));

        var production = await ProduceAsync(b.Admin, bigBread.Id, 4);
        var bagMovements = await b.Admin.GetFromJsonAsync<List<MovementResponse>>($"/api/inventory/{bag.Id}/movements");

        // 12 kg of flour out of 10: production goes on, flour ends at −2 and is reported. The bag keeps no
        // stock, so it only adds its last purchase cost: 12 × 20 + 4 × 0.50 = 242.
        Assert.Equal([b.Flour.Name], production.ShortIngredients);
        Assert.Equal(242m, production.IngredientsCost);
        Assert.Equal(-2m, await StockOfAsync(b.Admin, b.Flour.Id));
        Assert.Empty(bagMovements!);
        // Already negative: the next production does not report it again.
        Assert.Null((await ProduceAsync(b.Admin, bigBread.Id, 1)).ShortIngredients);
        await AssertLedgersAgreeAsync(b.Admin);
    }

    [Fact]
    public async Task A_product_without_recipe_moves_no_ingredients_and_a_new_version_is_used_from_then_on()
    {
        var b = await BakeryAsync();
        var plain = await TrackedProductAsync(b.Admin);

        var withoutRecipe = await ProduceAsync(b.Admin, plain.Id, 10);
        var first = await ProduceAsync(b.Admin, b.Concha.Id, 80);
        var second = await SaveRecipeAsync(b.Admin, b.Concha.Id, 80, new RecipeItemRequest(b.Flour.Id, 4m, Units.Kilogram.Id));
        var after = await ProduceAsync(b.Admin, b.Concha.Id, 80);

        Assert.Equal((null, null), (withoutRecipe.RecipeVersion, withoutRecipe.IngredientsCost));
        Assert.Equal((1, 2, 2), (first.RecipeVersion, second.Version, after.RecipeVersion));
        // v1 took 5 kg, v2 took 4 kg: 1 kg of flour left; milk and eggs were only in v1.
        Assert.Equal((1m, 1.5m, 20m),
            (await StockOfAsync(b.Admin, b.Flour.Id), await StockOfAsync(b.Admin, b.Milk.Id), await StockOfAsync(b.Admin, b.Eggs.Id)));
        Assert.Equal(80m, after.IngredientsCost);
    }

    [Fact]
    public async Task Before_the_opening_count_production_keeps_the_recipe_and_last_purchase_cost_but_moves_nothing()
    {
        // The shared test database never gets an opening count, so purchases leave no average cost.
        var admin = await factory.LoggedInAdminAsync();
        var supplier = await admin.CreateSupplierAsync();
        var flour = await admin.CreateIngredientAsync();
        await admin.RecordAsync(Request(supplier.Id, DaysAgo(1), Line(flour.Id, 1m, 10m, 180m)));
        var product = await TrackedProductAsync(admin);
        var recipe = await SaveRecipeAsync(admin, product.Id, 10, new RecipeItemRequest(flour.Id, 1m, Units.Kilogram.Id));

        var production = await ProduceAsync(admin, product.Id, 20);
        var movements = await admin.GetFromJsonAsync<List<MovementResponse>>($"/api/inventory/{flour.Id}/movements");

        Assert.Equal((1.8m, true), (recipe.PieceCost, recipe.IsComplete));
        Assert.Equal((1, 36m), (production.RecipeVersion, production.IngredientsCost));
        Assert.Empty(movements!);
    }

    [Fact]
    public async Task Concurrent_productions_of_the_same_recipe_take_every_portion()
    {
        var b = await BakeryAsync();
        var other = await TrackedProductAsync(b.Admin);
        await SaveRecipeAsync(b.Admin, other.Id, 1, new RecipeItemRequest(b.Flour.Id, 100m, Units.Gram.Id));

        var tasks = Enumerable.Range(0, 6).Select(i => ProduceAsync(i % 2 == 0 ? b.Admin : b.Cashier, i % 3 == 0 ? other.Id : b.Concha.Id, 8));
        await Task.WhenAll(tasks);

        // 4 productions of 8 conchas (0.5 kg each) and 2 of 8 others (0.8 kg each): 10 − 2 − 1.6 = 6.4.
        Assert.Equal(6.4m, await StockOfAsync(b.Admin, b.Flour.Id));
        await AssertLedgersAgreeAsync(b.Admin);
    }

    [Fact]
    public async Task Reversing_an_exit_taken_without_cost_does_not_lower_the_average_bought_since()
    {
        var b = await BakeryAsync();
        var butter = await b.Admin.CreateIngredientAsync();   // created after the opening count, never bought
        var cake = await TrackedProductAsync(b.Admin);
        await SaveRecipeAsync(b.Admin, cake.Id, 1, new RecipeItemRequest(butter.Id, 1m, Units.Kilogram.Id));

        var production = await ProduceAsync(b.Admin, cake.Id, 2);
        await b.Admin.RecordAsync(Request((await ScenarioAsync()).SupplierId, DaysAgo(0), Line(butter.Id, 1m, 10m, 300m)));
        var reversal = await b.Admin.PostAsJsonAsync($"/api/product-movements/{production.Id}/reverse", new ReverseProductMovementRequest(null));
        var inventory = await b.Admin.GetFromJsonAsync<InventoryResponse>("/api/inventory");
        var item = inventory!.Items.Single(i => i.IngredientId == butter.Id);

        // The exit had no cost to take, so the production cost is incomplete, and giving it back keeps the $30 average.
        Assert.Null(production.IngredientsCost);
        Assert.Equal(HttpStatusCode.Created, reversal.StatusCode);
        Assert.Equal((10m, 30m), (item.CurrentStock, item.AverageCost));
        await AssertLedgersAgreeAsync(b.Admin);
    }

    [Fact]
    public async Task Reversing_after_an_ingredient_stopped_being_kept_in_stock_leaves_it_without_stock()
    {
        var b = await BakeryAsync();
        var sugar = await b.Admin.CreateIngredientAsync();
        await b.Admin.RecordAsync(Request((await ScenarioAsync()).SupplierId, DaysAgo(0), Line(sugar.Id, 1m, 5m, 100m)));
        var cake = await TrackedProductAsync(b.Admin);
        await SaveRecipeAsync(b.Admin, cake.Id, 1, new RecipeItemRequest(sugar.Id, 5m, Units.Kilogram.Id));
        var production = await ProduceAsync(b.Admin, cake.Id, 1);
        var asIs = new IngredientRequest(sugar.Name, sugar.Category, sugar.BaseUnitId, false, null, null);
        (await b.Admin.PutAsJsonAsync($"/api/ingredients/{sugar.Id}", asIs)).EnsureSuccessStatusCode();

        var reversal = await b.Admin.PostAsJsonAsync($"/api/product-movements/{production.Id}/reverse", new ReverseProductMovementRequest(null));
        (await b.Admin.PutAsJsonAsync($"/api/ingredients/{sugar.Id}", asIs with { IsStockable = true })).EnsureSuccessStatusCode();

        // Unticked at 0 kg: the 5 kg are not given back to an ingredient nobody counts anymore.
        Assert.Equal(HttpStatusCode.Created, reversal.StatusCode);
        Assert.Equal(0m, await StockOfAsync(b.Admin, sugar.Id));
        await AssertLedgersAgreeAsync(b.Admin);
    }

    [Fact]
    public async Task A_backdated_opening_count_takes_out_what_later_productions_used()
    {
        var app = await IsolatedAppAsync("leavenops_test_recipes_opening");
        var admin = await LoginAsync(app, ApiFactory.AdminEmail, ApiFactory.AdminPassword);
        var supplier = await admin.CreateSupplierAsync();
        var flour = await admin.CreateIngredientAsync();
        await admin.RecordAsync(Request(supplier.Id, DaysAgo(5), Line(flour.Id, 1m, 10m, 200m)));
        var bread = await TrackedProductAsync(admin);
        await SaveRecipeAsync(admin, bread.Id, 1, new RecipeItemRequest(flour.Id, 1m, Units.Kilogram.Id));
        var kept = await ProduceAsync(admin, bread.Id, 3);
        var undone = await ProduceAsync(admin, bread.Id, 2);
        (await admin.PostAsJsonAsync($"/api/product-movements/{undone.Id}/reverse", new ReverseProductMovementRequest(null))).EnsureSuccessStatusCode();

        // Counted 8 kg two days ago; today's productions came after it: only the 3 not reversed are taken out.
        var opening = await admin.PostAsJsonAsync("/api/inventory/counts", new RecordCountRequest(Guid.NewGuid(),
            StockCountType.Opening, DaysAgo(2), "conteo de ejemplo", [new(flour.Id, 8m)]));
        opening.EnsureSuccessStatusCode();

        Assert.Equal(5m, await StockOfAsync(admin, flour.Id));
        await AssertLedgersAgreeAsync(admin);

        // Reversing a production the count took out gives its flour back.
        (await admin.PostAsJsonAsync($"/api/product-movements/{kept.Id}/reverse", new ReverseProductMovementRequest(null))).EnsureSuccessStatusCode();
        Assert.Equal(8m, await StockOfAsync(admin, flour.Id));
        await AssertLedgersAgreeAsync(admin);
    }

    [Fact]
    public async Task An_opening_count_dated_today_does_not_take_out_what_was_produced_today()
    {
        var app = await IsolatedAppAsync("leavenops_test_recipes_same_day");
        var admin = await LoginAsync(app, ApiFactory.AdminEmail, ApiFactory.AdminPassword);
        var flour = await admin.CreateIngredientAsync();
        var bread = await TrackedProductAsync(admin);
        await SaveRecipeAsync(admin, bread.Id, 1, new RecipeItemRequest(flour.Id, 1m, Units.Kilogram.Id));
        await ProduceAsync(admin, bread.Id, 3);

        // Like purchases of the count day, the count already reflects what was used that day.
        (await admin.PostAsJsonAsync("/api/inventory/counts", new RecordCountRequest(Guid.NewGuid(),
            StockCountType.Opening, DaysAgo(0), "conteo de ejemplo", [new(flour.Id, 8m)]))).EnsureSuccessStatusCode();

        Assert.Equal(8m, await StockOfAsync(admin, flour.Id));
        await AssertLedgersAgreeAsync(admin);
    }

    private static string Unique(string name) => $"{name} {Guid.NewGuid().ToString("N")[..8]}";

}
