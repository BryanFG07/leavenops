using System.Net.Http.Json;
using LeavenOps.Api.Modules.Catalog;
using LeavenOps.Api.Modules.Purchasing;

namespace LeavenOps.Api.Tests;

public static class PurchaseTestData
{
    // A date safely in the past in the business time zone (UTC-6), whatever the server clock.
    public static DateOnly DaysAgo(int days) => DateOnly.FromDateTime(DateTime.UtcNow.AddHours(-6)).AddDays(-days);

    public static PurchaseLineRequest Line(Guid ingredientId, decimal count, decimal size, decimal amount, Guid? unitId = null,
        string name = "Costal", string? brand = null) =>
        new(ingredientId, null, name, brand, size, unitId ?? Units.Kilogram.Id, false, count, amount);

    public static RecordPurchaseRequest Request(Guid supplierId, DateOnly date, params PurchaseLineRequest[] lines) =>
        new(Guid.NewGuid(), date, supplierId, PaymentMethod.Cash, null, lines.ToList());

    public static async Task<PurchaseResponse> RecordAsync(this HttpClient admin, RecordPurchaseRequest request)
    {
        var response = await admin.PostAsJsonAsync("/api/purchases", request with { AcknowledgeWarnings = true });
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"Purchase failed: {(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}");
        }
        return (await response.Content.ReadFromJsonAsync<PurchaseResponse>())!;
    }
}
