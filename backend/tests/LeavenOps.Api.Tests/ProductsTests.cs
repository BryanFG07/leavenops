using System.Net;
using System.Net.Http.Json;
using LeavenOps.Api.Modules.Catalog;
using LeavenOps.Api.Modules.Sales;
using static LeavenOps.Api.Tests.TestClients;

namespace LeavenOps.Api.Tests;

[Collection(ApiCollection.Name)]
public class ProductsTests(ApiFactory factory)
{
    [Fact]
    public async Task Admin_creates_a_product_with_regular_and_wholesale_prices()
    {
        var admin = await factory.LoggedInAdminAsync();
        var category = await admin.CreateCategoryAsync();
        var name = Unique("Concha  de vainilla");

        var response = await admin.PostAsJsonAsync("/api/products", new CreateProductRequest($" {name} ", category.Id, 14.5m, 12m, null));
        var product = await response.Content.ReadFromJsonAsync<ProductResponse>();
        var history = await admin.GetFromJsonAsync<List<PriceHistoryEntry>>($"/api/products/{product!.Id}/price-history");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(7, product.Id.Version);
        Assert.Equal((Shared.Text.NameKey.Clean(name), 14.5m, 12m, category.Name), (product.Name, product.Price, product.WholesalePrice, product.CategoryName));
        Assert.Equal(1, product.SortOrder);
        Assert.Equal([PriceType.Wholesale, PriceType.Retail], history!.Select(h => h.Type).Order().Reverse());
        Assert.All(history!, h => Assert.Equal("Admin", h.ChangedByName));
    }

    [Fact]
    public async Task Wholesale_price_is_optional()
    {
        var admin = await factory.LoggedInAdminAsync();
        var category = await admin.CreateCategoryAsync();

        var product = await admin.CreateProductAsync(category.Id, 10m);

        Assert.Null(product.WholesalePrice);
    }

    [Fact]
    public async Task Changing_a_price_keeps_the_history()
    {
        var admin = await factory.LoggedInAdminAsync();
        var category = await admin.CreateCategoryAsync();
        var product = await admin.CreateProductAsync(category.Id, 13m, 11m);

        await admin.PostAsJsonAsync($"/api/products/{product.Id}/price", new SetPriceRequest(PriceType.Retail, 15m));
        var removed = await admin.PostAsJsonAsync($"/api/products/{product.Id}/price", new SetPriceRequest(PriceType.Wholesale, null));
        var updated = await removed.Content.ReadFromJsonAsync<ProductResponse>();
        var history = await admin.GetFromJsonAsync<List<PriceHistoryEntry>>($"/api/products/{product.Id}/price-history");

        Assert.Equal((15m, (decimal?)null), (updated!.Price, updated.WholesalePrice));
        Assert.Equal(4, history!.Count);
        Assert.Contains(history, h => h is { Type: PriceType.Retail, Price: 15m });
        Assert.Contains(history, h => h is { Type: PriceType.Wholesale, Price: null });
    }

    [Fact]
    public async Task Category_price_change_updates_every_active_product()
    {
        var admin = await factory.LoggedInAdminAsync();
        var category = await admin.CreateCategoryAsync();
        var a = await admin.CreateProductAsync(category.Id, 13m);
        var b = await admin.CreateProductAsync(category.Id, 12m);
        var inactive = await admin.CreateProductAsync(category.Id, 12m);
        await admin.PatchAsJsonAsync($"/api/products/{inactive.Id}/active", new SetActiveRequest(false));

        var response = await admin.PostAsJsonAsync($"/api/product-categories/{category.Id}/price", new SetPriceRequest(PriceType.Retail, 14m));
        var result = await response.Content.ReadFromJsonAsync<CategoryPriceResponse>();
        var products = await admin.GetFromJsonAsync<List<ProductResponse>>($"/api/products?categoryId={category.Id}");

        Assert.Equal(2, result!.UpdatedProducts);
        Assert.Equal(14m, products!.Single(p => p.Id == a.Id).Price);
        Assert.Equal(14m, products.Single(p => p.Id == b.Id).Price);
        Assert.Equal(12m, products.Single(p => p.Id == inactive.Id).Price);
    }

    [Fact]
    public async Task Invalid_product_returns_field_errors()
    {
        var admin = await factory.LoggedInAdminAsync();
        var category = await admin.CreateCategoryAsync();
        await admin.PatchAsJsonAsync($"/api/product-categories/{category.Id}/active", new SetActiveRequest(false));

        var response = await admin.PostAsJsonAsync("/api/products", new CreateProductRequest(" ", category.Id, 0m, -1m, null));
        var body = await response.Content.ReadFromJsonAsync<ValidationBody>();
        var badType = await admin.PostAsJsonAsync($"/api/products/{Guid.NewGuid()}/price", new SetPriceRequest("promo", 5m));

        Assert.Equal(["required"], body!.Errors["name"]);
        Assert.Equal(["inactive"], body.Errors["categoryId"]);
        Assert.Equal(["must_be_positive"], body.Errors["price"]);
        Assert.Equal(["must_be_positive"], body.Errors["wholesalePrice"]);
        Assert.Equal(["invalid_type"], (await badType.Content.ReadFromJsonAsync<ValidationBody>())!.Errors["type"]);
    }

    [Fact]
    public async Task Product_and_category_names_are_unique_ignoring_case_and_accents()
    {
        var admin = await factory.LoggedInAdminAsync();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var category = await admin.CreateCategoryAsync($"Cafetería {suffix}");
        await admin.CreateProductAsync(category.Id, 20m, name: $"Café de olla {suffix}");

        var productDup = await admin.PostAsJsonAsync("/api/products", new CreateProductRequest($"cafe DE olla {suffix}", category.Id, 20m, null, null));
        var categoryDup = await admin.PostAsJsonAsync("/api/product-categories", new CategoryRequest($"cafeteria {suffix}", null));

        Assert.Equal(HttpStatusCode.Conflict, productDup.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, categoryDup.StatusCode);
    }

    [Fact]
    public async Task Cashier_reads_products_but_cannot_change_them()
    {
        var admin = await factory.LoggedInAdminAsync();
        var category = await admin.CreateCategoryAsync();
        var product = await admin.CreateProductAsync(category.Id, 13m, 11m);
        var cashier = await factory.LoggedInCashierAsync();

        var products = await cashier.GetFromJsonAsync<List<ProductResponse>>($"/api/products?categoryId={category.Id}");
        var categories = await cashier.GetAsync("/api/product-categories");
        var create = await cashier.PostAsJsonAsync("/api/products", new CreateProductRequest("x", category.Id, 1m, null, null));
        var price = await cashier.PostAsJsonAsync($"/api/products/{product.Id}/price", new SetPriceRequest(PriceType.Retail, 1m));
        var categoryPrice = await cashier.PostAsJsonAsync($"/api/product-categories/{category.Id}/price", new SetPriceRequest(PriceType.Retail, 1m));
        var history = await cashier.GetAsync($"/api/products/{product.Id}/price-history");
        var newCategory = await cashier.PostAsJsonAsync("/api/product-categories", new CategoryRequest("x", null));

        Assert.Equal(13m, Assert.Single(products!).Price);
        Assert.Equal(HttpStatusCode.OK, categories.StatusCode);
        Assert.All([create, price, categoryPrice, history, newCategory], r => Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode));
    }

    [Fact]
    public async Task Anonymous_users_cannot_read_products()
    {
        var response = await factory.CreateApiClient().GetAsync("/api/products");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
