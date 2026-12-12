using LeavenOps.Api.Shared.Http;
using LeavenOps.Api.Shared.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Npgsql;

namespace LeavenOps.Api.Tests;

// Runs the real API against a real PostgreSQL database that is recreated per test run.
// Override the connection with the LEAVENOPS_TEST_CONNECTION environment variable.
public class ApiFactory : WebApplicationFactory<Program>
{
    public const string AdminEmail = "admin@test.local";
    public const string AdminPassword = "AdminPass123!";

    public static readonly string ConnectionString =
        Environment.GetEnvironmentVariable("LEAVENOPS_TEST_CONNECTION")
        ?? "Host=localhost;Port=5432;Database=leavenops_test;Username=postgres;Password=postgres";

    // Uploaded receipts go to a temp folder outside the repository.
    public static readonly string AttachmentsPath = Path.Combine(Path.GetTempPath(), "leavenops-test-attachments");

    private static readonly Lock ResetLock = new();
    private static bool _databaseReset;

    public ApiFactory()
    {
        ResetDatabaseOnce();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Default"] = ConnectionString,
                ["Database:MigrateOnStartup"] = "true",
                ["Auth:RequireSecureCookie"] = "false",
                ["Auth:LoginAttemptsPerMinute"] = "1000",
                ["Seed:Admin:Name"] = "Admin",
                ["Seed:Admin:Email"] = AdminEmail,
                ["Seed:Admin:Password"] = AdminPassword,
                ["Storage:AttachmentsPath"] = AttachmentsPath,
            });
        });
    }

    public HttpClient CreateApiClient(WebApplicationFactory<Program>? factory = null)
    {
        var client = (factory ?? this).CreateClient();
        client.DefaultRequestHeaders.Add(ClientHeaderMiddleware.HeaderName, "tests");
        return client;
    }

    private static void ResetDatabaseOnce()
    {
        lock (ResetLock)
        {
            if (_databaseReset) return;

            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseNpgsql(ConnectionString)
                .UseSnakeCaseNamingConvention()
                .Options;
            using var db = new AppDbContext(options, TimeProvider.System);
            db.Database.EnsureDeleted();
            NpgsqlConnection.ClearAllPools();
            _databaseReset = true;
        }
    }
}

[CollectionDefinition(Name)]
public class ApiCollection : ICollectionFixture<ApiFactory>
{
    public const string Name = "api";
}
