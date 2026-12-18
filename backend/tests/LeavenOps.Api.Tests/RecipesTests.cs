using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using LeavenOps.Api.Modules.Catalog;
using LeavenOps.Api.Modules.Recipes;
using LeavenOps.Api.Modules.Sales;
using static LeavenOps.Api.Tests.SalesTestData;
using static LeavenOps.Api.Tests.TestClients;

namespace LeavenOps.Api.Tests;

// All quantities and costs here are example data, not real recipes of the business.
[Collection(ApiCollection.Name)]
public class RecipesTests(ApiFactory factory)
{
    private async Task<IngredientResponse> IngredientAsync(HttpClient admin, decimal? averageCost, Guid? baseUnitId = null)
    {
        var ingredient = await admin.CreateIngredientAsync(baseUnitId: baseUnitId);
        var cost = averageCost?.ToString(CultureInfo.InvariantCulture) ?? "NULL";
        await factory.ExecuteSqlAsync($"UPDATE ingredients SET average_cost = {cost} WHERE id = '{ingredient.Id}'");
        return ingredient;
    }

    private static async Task<RecipeResponse> SaveAsync(HttpClient admin, Guid productId, int yieldPieces, params RecipeItemRequest[] items)
    {
        var response = await admin.PutAsJsonAsync($"/api/products/{productId}/recipe", new SaveRecipeRequest(yieldPieces, null, items.ToList()));
        if (response.StatusCode != HttpStatusCode.OK) throw new InvalidOperationException(await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<RecipeResponse>())!;
    }

    private static RecipeItemRequest Item(Guid ingredientId, decimal quantity, Unit unit) => new(ingredientId, quantity, unit.Id);

    private static async Task<Dictionary<string, string>> ErrorsAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<TestClients.ValidationBody>();
        return body!.Errors.ToDictionary(e => e.Key, e => e.Value[0]);
    }

    [Fact]
    public async Task A_batch_recipe_converts_units_and_gives_cost_per_batch_and_piece_and_both_margins()
    {
        var admin = await factory.LoggedInAdminAsync();
        var flour = await IngredientAsync(admin, 20m);                         // $20 per kg
        var milk = await IngredientAsync(admin, 30m, Units.Liter.Id);          // $30 per L
        var eggs = await IngredientAsync(admin, 3m, Units.Piece.Id);           // $3 per piece
        var product = await admin.CreateProductAsync(14m, 12m);

        var recipe = await SaveAsync(admin, product.Id, 80,
            Item(flour.Id, 5000m, Units.Gram), Item(milk.Id, 500m, Units.Milliliter), Item(eggs.Id, 10m, Units.Piece));

        // 5 kg × 20 + 0.5 L × 30 + 10 × 3 = 145 per batch; 145 / 80 = 1.8125 per piece.
        Assert.Equal((1, 80, true, true), (recipe.Version, recipe.YieldPieces, recipe.IsCurrent, recipe.IsComplete));
        Assert.Equal((145m, 1.8125m), (recipe.BatchCost, recipe.PieceCost));
        Assert.Equal((0.8705m, 0.8490m), (recipe.Margin, recipe.WholesaleMargin));
        Assert.Equal([5m, 0.5m, 10m], recipe.Items.Select(i => i.BaseQuantity));
        Assert.Equal(("g", "kg", 100m), (recipe.Items[0].UnitCode, recipe.Items[0].BaseUnitCode, recipe.Items[0].Cost));
    }

    [Fact]
    public async Task A_per_piece_recipe_is_a_batch_of_one_and_a_missing_cost_makes_it_incomplete()
    {
        var admin = await factory.LoggedInAdminAsync();
        var flour = await IngredientAsync(admin, 20m);
        var filling = await IngredientAsync(admin, null);
        var product = await admin.CreateProductAsync(10m);

        var recipe = await SaveAsync(admin, product.Id, 1, Item(flour.Id, 60m, Units.Gram), Item(filling.Id, 20m, Units.Gram));
        var costs = await admin.GetFromJsonAsync<List<RecipeCostResponse>>("/api/recipes/costs");

        Assert.Equal((1.2m, 1.2m, false), (recipe.BatchCost, recipe.PieceCost, recipe.IsComplete));
        Assert.Null(recipe.Margin);
        Assert.Null(recipe.Items[1].Cost);
        Assert.False(costs!.Single(c => c.ProductId == product.Id).IsComplete);
    }

    [Fact]
    public async Task An_unused_recipe_is_edited_in_place_and_a_used_one_gets_a_new_version()
    {
        var admin = await factory.LoggedInAdminAsync();
        var flour = await IngredientAsync(admin, 20m);
        var product = await admin.CreateProductAsync(14m);

        var first = await SaveAsync(admin, product.Id, 40, Item(flour.Id, 2m, Units.Kilogram));
        var edited = await SaveAsync(admin, product.Id, 50, Item(flour.Id, 2m, Units.Kilogram));
        await factory.ExecuteSqlAsync(
            "INSERT INTO product_movements (id, product_id, business_date, type, quantity, recipe_id, created_by_id, created_at) "
            + $"SELECT gen_random_uuid(), '{product.Id}', current_date, 'production', 50, '{edited.Id}', created_by_id, now() FROM recipes WHERE id = '{edited.Id}'; "
            + $"UPDATE products SET current_stock = current_stock + 50 WHERE id = '{product.Id}'");
        var used = await admin.GetFromJsonAsync<RecipeResponse>($"/api/products/{product.Id}/recipe");
        var second = await SaveAsync(admin, product.Id, 60, Item(flour.Id, 3m, Units.Kilogram));
        var versions = await admin.GetFromJsonAsync<List<RecipeVersionResponse>>($"/api/products/{product.Id}/recipe/versions");
        var old = await admin.GetFromJsonAsync<RecipeResponse>($"/api/recipes/{edited.Id}");

        Assert.Equal((first.Id, 1, 50), (edited.Id, edited.Version, edited.YieldPieces));
        Assert.True(used!.IsUsed);
        Assert.Equal((2, 60, true), (second.Version, second.YieldPieces, second.IsCurrent));
        Assert.Equal([2, 1], versions!.Select(v => v.Version));
        Assert.Equal((false, 50, 2m), (old!.IsCurrent, old.YieldPieces, old.Items.Single().Quantity));
    }

    [Fact]
    public async Task Removing_a_recipe_keeps_it_as_history_and_the_product_has_none_again()
    {
        var admin = await factory.LoggedInAdminAsync();
        var flour = await IngredientAsync(admin, 20m);
        var product = await admin.CreateProductAsync(14m);
        await SaveAsync(admin, product.Id, 40, Item(flour.Id, 2m, Units.Kilogram));

        var removed = await admin.DeleteAsync($"/api/products/{product.Id}/recipe");
        var current = await admin.GetAsync($"/api/products/{product.Id}/recipe");
        var versions = await admin.GetFromJsonAsync<List<RecipeVersionResponse>>($"/api/products/{product.Id}/recipe/versions");
        var again = await SaveAsync(admin, product.Id, 30, Item(flour.Id, 1m, Units.Kilogram));

        Assert.Equal((HttpStatusCode.NoContent, HttpStatusCode.NoContent), (removed.StatusCode, current.StatusCode));
        Assert.False(versions!.Single().IsCurrent);
        Assert.Equal(2, again.Version);
    }

    [Fact]
    public async Task A_recipe_validates_yield_ingredients_quantities_and_compatible_units()
    {
        var admin = await factory.LoggedInAdminAsync();
        var flour = await IngredientAsync(admin, 20m);
        var inactive = await IngredientAsync(admin, 5m);
        await admin.PatchAsJsonAsync($"/api/ingredients/{inactive.Id}/active", new SetActiveRequest(false));
        var product = await admin.CreateProductAsync(14m);

        var empty = await admin.PutAsJsonAsync($"/api/products/{product.Id}/recipe", new SaveRecipeRequest(0, null, []));
        var bad = await admin.PutAsJsonAsync($"/api/products/{product.Id}/recipe", new SaveRecipeRequest(10, null, [
            Item(flour.Id, 1m, Units.Liter), Item(flour.Id, 1m, Units.Kilogram), Item(Guid.NewGuid(), 0m, Units.Gram),
            Item(inactive.Id, 1m, Units.Kilogram)]));
        var perPiece = await admin.PutAsJsonAsync($"/api/products/{product.Id}/recipe",
            new SaveRecipeRequest(1, null, [Item(flour.Id, 101m, Units.Kilogram)]));
        var missing = await admin.PutAsJsonAsync($"/api/products/{Guid.NewGuid()}/recipe",
            new SaveRecipeRequest(10, null, [Item(flour.Id, 1m, Units.Kilogram)]));

        var emptyErrors = await ErrorsAsync(empty);
        Assert.Equal(("must_be_positive", "required"), (emptyErrors["yieldPieces"], emptyErrors["items"]));
        var errors = await ErrorsAsync(bad);
        Assert.Equal("incompatible_unit", errors["items[0].unitId"]);
        Assert.Equal("duplicate", errors["items[1].ingredientId"]);
        Assert.Equal(("not_found", "must_be_positive"), (errors["items[2].ingredientId"], errors["items[2].quantity"]));
        Assert.Equal("inactive", errors["items[3].ingredientId"]);
        Assert.Equal("too_much_per_piece", (await ErrorsAsync(perPiece))["items[0].quantity"]);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.GetAsync($"/api/products/{product.Id}/recipe")).StatusCode);
    }

    [Fact]
    public async Task The_base_unit_of_an_ingredient_used_in_a_recipe_cannot_change()
    {
        var admin = await factory.LoggedInAdminAsync();
        var butter = await IngredientAsync(admin, null);
        var product = await admin.CreateProductAsync(14m);
        await SaveAsync(admin, product.Id, 40, Item(butter.Id, 450m, Units.Gram));

        var response = await admin.PutAsJsonAsync($"/api/ingredients/{butter.Id}",
            new IngredientRequest(butter.Name, butter.Category, Units.Piece.Id, null, null, null));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("base_unit_locked", (await response.Content.ReadFromJsonAsync<ErrorBody>())!.Error);
    }

    [Fact]
    public async Task Only_the_admin_sees_or_changes_recipes_and_costs()
    {
        var admin = await factory.LoggedInAdminAsync();
        var cashier = await factory.LoggedInCashierAsync();
        var flour = await IngredientAsync(admin, 20m);
        var product = await admin.CreateProductAsync(14m);
        await SaveAsync(admin, product.Id, 40, Item(flour.Id, 2m, Units.Kilogram));

        var statuses = new[]
        {
            (await cashier.GetAsync($"/api/products/{product.Id}/recipe")).StatusCode,
            (await cashier.GetAsync("/api/recipes/costs")).StatusCode,
            (await cashier.PutAsJsonAsync($"/api/products/{product.Id}/recipe", new SaveRecipeRequest(1, null, [Item(flour.Id, 1m, Units.Kilogram)]))).StatusCode,
            (await cashier.DeleteAsync($"/api/products/{product.Id}/recipe")).StatusCode,
        };

        Assert.All(statuses, s => Assert.Equal(HttpStatusCode.Forbidden, s));
    }
}
