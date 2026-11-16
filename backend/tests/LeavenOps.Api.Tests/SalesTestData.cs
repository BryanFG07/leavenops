using System.Net.Http.Json;
using LeavenOps.Api.Modules.Sales;

namespace LeavenOps.Api.Tests;

public static class SalesTestData
{
    public static async Task<CategoryResponse> CreateCategoryAsync(this HttpClient admin, string? name = null)
    {
        var response = await admin.PostAsJsonAsync("/api/product-categories", new CategoryRequest(name ?? TestClients.Unique("Pan dulce"), null));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<CategoryResponse>())!;
    }

    public static async Task<ProductResponse> CreateProductAsync(this HttpClient admin, Guid categoryId, decimal price,
        decimal? wholesalePrice = null, string? name = null)
    {
        var response = await admin.PostAsJsonAsync("/api/products",
            new CreateProductRequest(name ?? TestClients.Unique("Concha"), categoryId, price, wholesalePrice, null));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ProductResponse>())!;
    }
}
