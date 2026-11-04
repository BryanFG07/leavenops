using System.Net.Http.Json;
using LeavenOps.Api.Modules.Auth;
using LeavenOps.Api.Modules.Catalog;

namespace LeavenOps.Api.Tests;

public static class TestClients
{
    private const string CashierPassword = "Cajero123!";
    private static readonly SemaphoreSlim CashierLock = new(1, 1);
    private static string? _cashierEmail;

    public static async Task<HttpClient> LoggedInAdminAsync(this ApiFactory factory)
    {
        var client = factory.CreateApiClient();
        var response = await client.PostAsJsonAsync("/api/auth/login",
            new LoginRequest(ApiFactory.AdminEmail, ApiFactory.AdminPassword));
        response.EnsureSuccessStatusCode();
        return client;
    }

    public static async Task<HttpClient> LoggedInCashierAsync(this ApiFactory factory)
    {
        await CashierLock.WaitAsync();
        try
        {
            if (_cashierEmail is null)
            {
                var admin = await factory.LoggedInAdminAsync();
                var email = $"cashier-{Guid.NewGuid():N}@test.local";
                var created = await admin.PostAsJsonAsync("/api/users",
                    new CreateUserRequest("Cajero", email, CashierPassword, UserRole.Cashier));
                created.EnsureSuccessStatusCode();
                _cashierEmail = email;
            }
        }
        finally
        {
            CashierLock.Release();
        }

        var client = factory.CreateApiClient();
        var login = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(_cashierEmail, CashierPassword));
        login.EnsureSuccessStatusCode();
        return client;
    }

    public static string Unique(string prefix) => $"{prefix} {Guid.NewGuid().ToString("N")[..8]}";

    public static async Task<IngredientResponse> CreateIngredientAsync(this HttpClient admin, string? name = null,
        Guid? baseUnitId = null, string category = IngredientCategory.Ingredient)
    {
        var response = await admin.PostAsJsonAsync("/api/ingredients",
            new IngredientRequest(name ?? Unique("Harina"), category, baseUnitId ?? Units.Kilogram.Id, null, null, null));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<IngredientResponse>())!;
    }

    public static async Task<SupplierResponse> CreateSupplierAsync(this HttpClient admin, string? name = null)
    {
        var response = await admin.PostAsJsonAsync("/api/suppliers", new SupplierRequest(name ?? Unique("Proveedor"), null, null));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<SupplierResponse>())!;
    }

    public record ValidationBody(Dictionary<string, string[]> Errors);

    public record ErrorBody(string Error);
}
