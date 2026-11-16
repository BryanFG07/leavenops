using System.Net;
using System.Net.Http.Json;
using LeavenOps.Api.Modules.Sales;
using LeavenOps.Api.Shared.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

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

    public static async Task<ProductResponse> CreateProductAsync(this HttpClient admin, decimal price, decimal? wholesalePrice = null)
    {
        var category = await admin.CreateCategoryAsync();
        return await admin.CreateProductAsync(category.Id, price, wholesalePrice);
    }

    public static async Task<CashSessionResponse?> CurrentCashSessionAsync(this HttpClient client)
    {
        var response = await client.GetAsync("/api/cash-sessions/current");
        response.EnsureSuccessStatusCode();
        return response.StatusCode == HttpStatusCode.NoContent
            ? null
            : await response.Content.ReadFromJsonAsync<CashSessionResponse>();
    }

    // Starts the test with a fresh open register for today.
    public static async Task<CashSessionResponse> FreshCashSessionAsync(this ApiFactory factory, HttpClient client, decimal openingAmount = 500m)
    {
        await factory.CloseOpenCashSessionsAsync();
        var response = await client.PostAsJsonAsync("/api/cash-sessions", new OpenCashSessionRequest(openingAmount));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<CashSessionResponse>())!;
    }

    // Closes whatever register is open directly in the database, so each test controls its own.
    public static async Task CloseOpenCashSessionsAsync(this ApiFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.ExecuteSqlRawAsync(
            "UPDATE cash_sessions SET status = 'closed', closed_at = now(), closed_by_id = opened_by_id, "
            + "expected_cash = 0, counted_cash = 0, difference = 0 WHERE status = 'open'");
    }

    public static async Task ExecuteSqlAsync(this ApiFactory factory, string sql)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.ExecuteSqlRawAsync(sql);
    }

    public static RecordSaleRequest Sale((Guid ProductId, int Quantity)[] lines, bool? wholesale,
        List<SalePaymentRequest> payments, decimal? discount = null, string? discountReason = null, Guid? key = null) =>
        new(key ?? Guid.NewGuid(), wholesale, lines.Select(l => new SaleLineRequest(l.ProductId, l.Quantity)).ToList(),
            discount, discountReason, payments);

    public static async Task<SaleResponse> RecordSaleAsync(this HttpClient client, RecordSaleRequest request)
    {
        var response = await client.PostAsJsonAsync("/api/sales", request);
        if (response.StatusCode != HttpStatusCode.Created)
        {
            throw new InvalidOperationException($"{response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        }
        return (await response.Content.ReadFromJsonAsync<SaleResponse>())!;
    }

    // One product, paid in exact cash.
    public static Task<SaleResponse> SellAsync(this HttpClient client, ProductResponse product, int quantity = 1) =>
        client.RecordSaleAsync(Sale([(product.Id, quantity)], null,
            [new SalePaymentRequest(SalePaymentMethod.Cash, product.Price * quantity, null, null)]));
}
