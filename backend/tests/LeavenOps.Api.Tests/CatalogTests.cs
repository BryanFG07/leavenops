using System.Net;
using System.Net.Http.Json;
using LeavenOps.Api.Modules.Catalog;
using LeavenOps.Api.Shared.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static LeavenOps.Api.Tests.TestClients;

namespace LeavenOps.Api.Tests;

[Collection(ApiCollection.Name)]
public class CatalogTests(ApiFactory factory)
{
    [Fact]
    public async Task Units_are_seeded_with_their_factors()
    {
        var admin = await factory.LoggedInAdminAsync();

        var units = await admin.GetFromJsonAsync<List<UnitResponse>>("/api/units");

        Assert.Equal(["kg", "g", "l", "ml", "pc"], units!.Select(u => u.Code));
        Assert.Equal(0.001m, units.Single(u => u.Code == "g").FactorToBase);
        Assert.Equal(UnitDimension.Volume, units.Single(u => u.Code == "ml").Dimension);
    }

    [Fact]
    public async Task Decimals_travel_as_strings()
    {
        var admin = await factory.LoggedInAdminAsync();

        var json = await admin.GetStringAsync("/api/units");

        Assert.Contains("\"factorToBase\":\"0.001\"", json);
    }

    [Fact]
    public async Task Admin_creates_an_ingredient_with_a_clean_name()
    {
        var admin = await factory.LoggedInAdminAsync();
        var name = Unique("Harina   de  trigo");

        var response = await admin.PostAsJsonAsync("/api/ingredients",
            new IngredientRequest($"  {name} ", IngredientCategory.Ingredient, Units.Kilogram.Id, null, 10m, " para pan "));
        var ingredient = await response.Content.ReadFromJsonAsync<IngredientResponse>();

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(7, ingredient!.Id.Version);
        Assert.Equal(NameKeyClean(name), ingredient.Name);
        Assert.Equal("kg", ingredient.BaseUnitCode);
        Assert.True(ingredient.IsStockable);
        Assert.Equal(10m, ingredient.MinStock);
        Assert.Equal("para pan", ingredient.Notes);
        Assert.Null(ingredient.LastUnitCost);
    }

    [Fact]
    public async Task Ingredient_names_are_unique_ignoring_case_accents_and_spaces()
    {
        var admin = await factory.LoggedInAdminAsync();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        await admin.CreateIngredientAsync($"Azúcar Glass {suffix}");

        var duplicate = await admin.PostAsJsonAsync("/api/ingredients",
            new IngredientRequest($"azucar  GLASS {suffix}", IngredientCategory.Ingredient, Units.Kilogram.Id, null, null, null));
        var body = await duplicate.Content.ReadFromJsonAsync<ErrorBody>();

        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal("name_taken", body!.Error);
    }

    [Fact]
    public async Task Invalid_ingredient_returns_field_errors()
    {
        var admin = await factory.LoggedInAdminAsync();

        var response = await admin.PostAsJsonAsync("/api/ingredients",
            new IngredientRequest(" ", "flour", Units.Gram.Id, null, -1m, null));
        var body = await response.Content.ReadFromJsonAsync<ValidationBody>();

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(["required"], body!.Errors["name"]);
        Assert.Equal(["invalid_category"], body.Errors["category"]);
        Assert.Equal(["invalid_base_unit"], body.Errors["baseUnitId"]);
        Assert.Equal(["must_not_be_negative"], body.Errors["minStock"]);
    }

    [Fact]
    public async Task Search_ignores_accents_and_filters_by_active()
    {
        var admin = await factory.LoggedInAdminAsync();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var ingredient = await admin.CreateIngredientAsync($"Ajonjolí {suffix}", category: IngredientCategory.Topping);

        var found = await admin.GetFromJsonAsync<List<IngredientResponse>>($"/api/ingredients?search=ajonjoli%20{suffix}");
        await admin.PatchAsJsonAsync($"/api/ingredients/{ingredient.Id}/active", new SetActiveRequest(false));
        var active = await admin.GetFromJsonAsync<List<IngredientResponse>>($"/api/ingredients?search={suffix}&active=true");
        var inactive = await admin.GetFromJsonAsync<List<IngredientResponse>>($"/api/ingredients?search={suffix}&active=false");

        Assert.Equal(ingredient.Id, Assert.Single(found!).Id);
        Assert.Empty(active!);
        Assert.False(Assert.Single(inactive!).IsActive);
    }

    [Fact]
    public async Task Admin_updates_an_ingredient()
    {
        var admin = await factory.LoggedInAdminAsync();
        var ingredient = await admin.CreateIngredientAsync();
        var newName = Unique("Relleno de piña");

        var response = await admin.PutAsJsonAsync($"/api/ingredients/{ingredient.Id}",
            new IngredientRequest(newName, IngredientCategory.Filling, Units.Kilogram.Id, false, 2.5m, "nota"));
        var updated = await response.Content.ReadFromJsonAsync<IngredientResponse>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(newName, updated!.Name);
        Assert.Equal(IngredientCategory.Filling, updated.Category);
        Assert.False(updated.IsStockable);
        Assert.Equal(2.5m, updated.MinStock);
    }

    [Fact]
    public async Task Base_unit_can_change_until_something_depends_on_it()
    {
        var admin = await factory.LoggedInAdminAsync();
        var ingredient = await admin.CreateIngredientAsync();
        var asLiters = new IngredientRequest(ingredient.Name, ingredient.Category, Units.Liter.Id, null, null, null);
        var asPieces = asLiters with { BaseUnitId = Units.Piece.Id };

        var beforeDependency = await admin.PutAsJsonAsync($"/api/ingredients/{ingredient.Id}", asLiters);
        await admin.PostAsJsonAsync("/api/packages",
            new PackageRequest(ingredient.Id, "Botella", null, 1m, Units.Liter.Id, false));
        var afterDependency = await admin.PutAsJsonAsync($"/api/ingredients/{ingredient.Id}", asPieces);
        var body = await afterDependency.Content.ReadFromJsonAsync<ErrorBody>();

        Assert.Equal(HttpStatusCode.OK, beforeDependency.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, afterDependency.StatusCode);
        Assert.Equal("base_unit_locked", body!.Error);
    }

    [Fact]
    public async Task Suppliers_are_created_updated_and_unique()
    {
        var admin = await factory.LoggedInAdminAsync();
        var name = Unique("Proveedor Norte");

        var created = await admin.PostAsJsonAsync("/api/suppliers", new SupplierRequest(name, " 81 1234 5678 ", null));
        var supplier = await created.Content.ReadFromJsonAsync<SupplierResponse>();
        var duplicate = await admin.PostAsJsonAsync("/api/suppliers", new SupplierRequest(name.ToUpperInvariant(), null, null));
        var updated = await admin.PutAsJsonAsync($"/api/suppliers/{supplier!.Id}", new SupplierRequest(name + " SA", null, "entrega martes"));
        var list = await admin.GetFromJsonAsync<List<SupplierResponse>>("/api/suppliers");

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal("81 1234 5678", supplier.Phone);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        Assert.Contains(list!, s => s.Id == supplier.Id && s.Name == name + " SA" && s.Notes == "entrega martes" && s.Phone is null);
    }

    [Fact]
    public async Task Package_unit_must_match_the_ingredient_dimension()
    {
        var admin = await factory.LoggedInAdminAsync();
        var ingredient = await admin.CreateIngredientAsync();

        var inLiters = await admin.PostAsJsonAsync("/api/packages",
            new PackageRequest(ingredient.Id, "Bolsa", null, 1m, Units.Liter.Id, false));
        var inGrams = await admin.PostAsJsonAsync("/api/packages",
            new PackageRequest(ingredient.Id, " Bolsa ", " Nevada ", 450m, Units.Gram.Id, false));
        var errors = await inLiters.Content.ReadFromJsonAsync<ValidationBody>();
        var package = await inGrams.Content.ReadFromJsonAsync<PackageResponse>();
        var list = await admin.GetFromJsonAsync<List<PackageResponse>>($"/api/packages?ingredientId={ingredient.Id}");

        Assert.Equal(["incompatible_unit"], errors!.Errors["unitId"]);
        Assert.Equal(HttpStatusCode.Created, inGrams.StatusCode);
        Assert.Equal("Bolsa", package!.Name);
        Assert.Equal("Nevada", package.Brand);
        Assert.Equal("g", package.UnitCode);
        Assert.Equal(package.Id, Assert.Single(list!).Id);
    }

    [Fact]
    public async Task Invalid_package_returns_field_errors()
    {
        var admin = await factory.LoggedInAdminAsync();

        var response = await admin.PostAsJsonAsync("/api/packages", new PackageRequest(Guid.NewGuid(), "", null, 0m, null, null));
        var body = await response.Content.ReadFromJsonAsync<ValidationBody>();

        Assert.Equal(["not_found"], body!.Errors["ingredientId"]);
        Assert.Equal(["required"], body.Errors["name"]);
        Assert.Equal(["must_be_positive"], body.Errors["size"]);
        Assert.Equal(["required"], body.Errors["unitId"]);
    }

    [Fact]
    public async Task Admin_updates_and_deactivates_a_package()
    {
        var admin = await factory.LoggedInAdminAsync();
        var ingredient = await admin.CreateIngredientAsync();
        var created = await admin.PostAsJsonAsync("/api/packages",
            new PackageRequest(ingredient.Id, "Costal", "Selecta", 25m, Units.Kilogram.Id, false));
        var package = await created.Content.ReadFromJsonAsync<PackageResponse>();

        var updated = await admin.PutAsJsonAsync($"/api/packages/{package!.Id}",
            new PackageRequest(null, "Costal", null, 20m, Units.Kilogram.Id, false));
        await admin.PatchAsJsonAsync($"/api/packages/{package.Id}/active", new SetActiveRequest(false));
        var active = await admin.GetFromJsonAsync<List<PackageResponse>>($"/api/packages?ingredientId={ingredient.Id}&active=true");
        var result = await updated.Content.ReadFromJsonAsync<PackageResponse>();

        Assert.Equal(20m, result!.Size);
        Assert.Null(result.Brand);
        Assert.Empty(active!);
    }

    [Theory]
    [InlineData("GET", "/api/units")]
    [InlineData("GET", "/api/ingredients")]
    [InlineData("POST", "/api/ingredients")]
    [InlineData("GET", "/api/suppliers")]
    [InlineData("POST", "/api/suppliers")]
    [InlineData("GET", "/api/packages")]
    [InlineData("POST", "/api/packages")]
    public async Task Cashier_cannot_use_the_catalog(string method, string path)
    {
        var cashier = await factory.LoggedInCashierAsync();

        var response = await cashier.SendAsync(new HttpRequestMessage(new HttpMethod(method), path)
        {
            Content = method == "GET" ? null : JsonContent.Create(new { }),
        });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Catalog_seed_file_loads_suppliers_and_ingredients_once()
    {
        var database = new NpgsqlConnectionStringBuilder(ApiFactory.ConnectionString) { Database = "leavenops_test_seed" }.ConnectionString;
        var seedFile = Path.Combine(Path.GetTempPath(), $"leavenops-seed-{Guid.NewGuid():N}.json");
        await File.WriteAllTextAsync(seedFile, """
            {
              "suppliers": [{ "name": "Proveedor de ejemplo", "phone": "81 0000 0000" }],
              "ingredients": [
                { "name": "Harina de trigo", "category": "ingredient", "baseUnit": "kg" },
                { "name": "Huevo", "category": "ingredient", "baseUnit": "pc" }
              ]
            }
            """);
        await using (var reset = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(database).UseSnakeCaseNamingConvention().Options, TimeProvider.System))
        {
            await reset.Database.EnsureDeletedAsync();
        }
        NpgsqlConnection.ClearAllPools();

        try
        {
            await using var seeded = factory.WithWebHostBuilder(b => b.ConfigureAppConfiguration((_, c) =>
                c.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:Default"] = database,
                    ["Seed:CatalogFile"] = seedFile,
                })));
            var client = seeded.CreateClient();

            using var scope = seeded.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var ingredients = await db.Ingredients.Include(i => i.BaseUnit).OrderBy(i => i.Name).ToListAsync();
            var suppliers = await db.Suppliers.ToListAsync();

            Assert.Equal(["Harina de trigo", "Huevo"], ingredients.Select(i => i.Name));
            Assert.Equal("pc", ingredients[1].BaseUnit.Code);
            Assert.Equal("81 0000 0000", Assert.Single(suppliers).Phone);
            Assert.All(ingredients, i => Assert.Null(i.LastUnitCost));
            Assert.NotNull(client);
        }
        finally
        {
            File.Delete(seedFile);
            NpgsqlConnection.ClearAllPools();
        }
    }

    private static string NameKeyClean(string value) => LeavenOps.Api.Shared.Text.NameKey.Clean(value);
}
