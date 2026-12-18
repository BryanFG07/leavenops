using LeavenOps.Api.Modules.Auth;
using LeavenOps.Api.Modules.Catalog;
using LeavenOps.Api.Modules.Inventory;
using LeavenOps.Api.Modules.Purchasing;
using LeavenOps.Api.Shared.Http;
using LeavenOps.Api.Shared.Persistence;
using LeavenOps.Api.Shared.Time;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Optional, git-ignored settings for this installation (business name, private file paths).
// Environment variables still override it.
builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: false);
builder.Configuration.AddEnvironmentVariables();

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<BusinessClock>();
builder.Services.AddSingleton<LeavenOps.Api.Modules.Attachments.AttachmentStorage>();
builder.Services.AddScoped<PurchasePreparer>();
builder.Services.AddScoped<PurchaseWarnings>();
builder.Services.AddScoped<InventoryLedger>();
builder.Services.AddScoped<LeavenOps.Api.Modules.Production.ProductStockLedger>();
builder.Services.AddScoped<LeavenOps.Api.Modules.Recipes.RecipeConsumption>();
builder.Services.AddScoped<PurchaseInventory>();
builder.Services.AddScoped<IPurchaseInventory>(sp => sp.GetRequiredService<PurchaseInventory>());
builder.Services.AddScoped<StockCounter>();
builder.Services.AddDbContext<AppDbContext>(options => options
    .UseNpgsql(builder.Configuration.GetConnectionString("Default"))
    .UseSnakeCaseNamingConvention());

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new DecimalStringConverter());
        options.JsonSerializerOptions.Converters.Add(new NullableDecimalStringConverter());
        options.JsonSerializerOptions.Converters.Add(new EmptyStringAsNullConverter<Guid>());
        options.JsonSerializerOptions.Converters.Add(new EmptyStringAsNullConverter<DateOnly>());
    })
    .ConfigureApiBehaviorOptions(options => options.InvalidModelStateResponseFactory = InvalidJsonResponse.Create);
builder.Services.AddLeavenOpsAuth(builder.Configuration);
builder.Services.AddProblemDetails();

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    // The API runs behind the nginx container; trust its X-Forwarded-* headers.
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

var app = builder.Build();

if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
}

await AdminSeeder.SeedAsync(app.Services, app.Configuration, app.Logger);
await CatalogSeeder.SeedAsync(app.Services, app.Configuration, app.Environment, app.Logger);

app.UseForwardedHeaders();
app.UseExceptionHandler();
app.UseMiddleware<ClientHeaderMiddleware>();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();

public partial class Program;
