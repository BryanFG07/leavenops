using System.Net;
using System.Net.Http.Json;
using LeavenOps.Api.Modules.Auth;
using LeavenOps.Api.Shared.Http;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;

namespace LeavenOps.Api.Tests;

[Collection(ApiCollection.Name)]
public class AuthTests(ApiFactory factory)
{
    [Fact]
    public async Task Health_is_public()
    {
        var response = await factory.CreateApiClient().GetAsync("/api/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Me_requires_authentication()
    {
        var response = await factory.CreateApiClient().GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Seeded_admin_can_log_in_and_read_profile()
    {
        var client = factory.CreateApiClient();

        var login = await client.PostAsJsonAsync("/api/auth/login",
            new LoginRequest(ApiFactory.AdminEmail, ApiFactory.AdminPassword));
        var me = await client.GetFromJsonAsync<UserResponse>("/api/auth/me");

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.NotNull(me);
        Assert.Equal(UserRole.Admin, me.Role);
        Assert.Equal(ApiFactory.AdminEmail, me.Email);
        Assert.Equal(7, me.Id.Version);
    }

    [Fact]
    public async Task Login_ignores_email_case_and_surrounding_spaces()
    {
        var response = await factory.CreateApiClient().PostAsJsonAsync("/api/auth/login",
            new LoginRequest("  ADMIN@Test.Local ", ApiFactory.AdminPassword));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData(ApiFactory.AdminEmail, "wrong-password")]
    [InlineData("nobody@test.local", ApiFactory.AdminPassword)]
    [InlineData("", "")]
    public async Task Invalid_credentials_are_rejected(string email, string password)
    {
        var response = await factory.CreateApiClient().PostAsJsonAsync("/api/auth/login",
            new LoginRequest(email, password));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Logout_ends_the_session()
    {
        var client = await LoggedInAdminAsync();

        var logout = await client.PostAsync("/api/auth/logout", null);
        var me = await client.GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, me.StatusCode);
    }

    [Fact]
    public async Task State_changing_requests_without_client_header_are_rejected()
    {
        var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/auth/login",
            new LoginRequest(ApiFactory.AdminEmail, ApiFactory.AdminPassword));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Admin_creates_cashier_who_cannot_manage_users()
    {
        var admin = await LoggedInAdminAsync();
        var email = $"cajero-{Guid.NewGuid():N}@test.local";

        var created = await admin.PostAsJsonAsync("/api/users",
            new CreateUserRequest("Cajero", email, "Cajero123!", UserRole.Cashier));

        var cashier = factory.CreateApiClient();
        var login = await cashier.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, "Cajero123!"));
        var listAsCashier = await cashier.GetAsync("/api/users");
        var me = await cashier.GetFromJsonAsync<UserResponse>("/api/auth/me");

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, listAsCashier.StatusCode);
        Assert.Equal(UserRole.Cashier, me!.Role);
    }

    [Fact]
    public async Task Duplicate_email_is_rejected_regardless_of_case()
    {
        var admin = await LoggedInAdminAsync();
        var email = $"dup-{Guid.NewGuid():N}@test.local";

        await admin.PostAsJsonAsync("/api/users", new CreateUserRequest("Uno", email, "Password123!", UserRole.Cashier));
        var duplicate = await admin.PostAsJsonAsync("/api/users",
            new CreateUserRequest("Dos", email.ToUpperInvariant(), "Password123!", UserRole.Cashier));

        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
    }

    [Fact]
    public async Task Invalid_user_data_returns_field_errors()
    {
        var admin = await LoggedInAdminAsync();

        var response = await admin.PostAsJsonAsync("/api/users",
            new CreateUserRequest("", "not-an-email", "short", "owner"));
        var body = await response.Content.ReadFromJsonAsync<ValidationBody>();

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(["required"], body!.Errors["name"]);
        Assert.Equal(["invalid_email"], body.Errors["email"]);
        Assert.Equal(["too_short"], body.Errors["password"]);
        Assert.Equal(["invalid_role"], body.Errors["role"]);
    }

    [Fact]
    public async Task Login_is_rate_limited()
    {
        using var limited = factory.WithWebHostBuilder(b => b.ConfigureAppConfiguration((_, c) =>
            c.AddInMemoryCollection(new Dictionary<string, string?> { ["Auth:LoginAttemptsPerMinute"] = "2" })));
        var client = factory.CreateApiClient(limited);
        var attempt = () => client.PostAsJsonAsync("/api/auth/login", new LoginRequest(ApiFactory.AdminEmail, "wrong"));

        await attempt();
        await attempt();
        var third = await attempt();

        Assert.Equal(HttpStatusCode.TooManyRequests, third.StatusCode);
    }

    private async Task<HttpClient> LoggedInAdminAsync()
    {
        var client = factory.CreateApiClient();
        var response = await client.PostAsJsonAsync("/api/auth/login",
            new LoginRequest(ApiFactory.AdminEmail, ApiFactory.AdminPassword));
        response.EnsureSuccessStatusCode();
        return client;
    }

    private record ValidationBody(Dictionary<string, string[]> Errors);
}
