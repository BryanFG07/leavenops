using System.Text.Json;
using LeavenOps.Api.Shared.Persistence;
using LeavenOps.Api.Shared.Text;
using Microsoft.EntityFrameworkCore;

namespace LeavenOps.Api.Modules.Catalog;

// Loads the initial catalog (ingredients and suppliers, no purchases) from a JSON file
// configured in Seed:CatalogFile. Runs only while both tables are empty.
// The real file holds business data, so it lives outside version control.
public static class CatalogSeeder
{
    public record SeedFile(List<SeedSupplier>? Suppliers, List<SeedIngredient>? Ingredients);
    public record SeedSupplier(string Name, string? Phone, string? Notes);
    public record SeedIngredient(string Name, string Category, string BaseUnit, string? Notes);

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static async Task SeedAsync(IServiceProvider services, IConfiguration config, IHostEnvironment env, ILogger logger)
    {
        var configured = config["Seed:CatalogFile"];
        if (string.IsNullOrWhiteSpace(configured)) return;

        var path = Path.IsPathRooted(configured) ? configured : Path.Combine(env.ContentRootPath, configured);
        if (!File.Exists(path))
        {
            logger.LogInformation("Catalog seed file {Path} not found; skipping catalog seed.", path);
            return;
        }

        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        if (await db.Ingredients.AnyAsync() || await db.Suppliers.AnyAsync()) return;

        var seed = JsonSerializer.Deserialize<SeedFile>(await File.ReadAllTextAsync(path), JsonOptions)
            ?? throw new InvalidOperationException($"Catalog seed file {path} is empty.");

        var units = await db.Units.ToDictionaryAsync(u => u.Code);
        var keys = new HashSet<string>();

        foreach (var s in seed.Suppliers ?? [])
        {
            var name = NameKey.Clean(s.Name);
            if (!keys.Add("s:" + NameKey.From(name))) throw new InvalidOperationException($"Duplicate supplier in seed: {name}");
            db.Suppliers.Add(new Supplier { Name = name, NameKey = NameKey.From(name), Phone = s.Phone, Notes = s.Notes });
        }

        foreach (var i in seed.Ingredients ?? [])
        {
            var name = NameKey.Clean(i.Name);
            if (!keys.Add("i:" + NameKey.From(name))) throw new InvalidOperationException($"Duplicate ingredient in seed: {name}");
            if (!IngredientCategory.IsValid(i.Category)) throw new InvalidOperationException($"Invalid category for {name}: {i.Category}");
            if (!units.TryGetValue(i.BaseUnit, out var unit) || !unit.IsBase)
            {
                throw new InvalidOperationException($"Invalid base unit for {name}: {i.BaseUnit}");
            }

            db.Ingredients.Add(new Ingredient
            {
                Name = name,
                NameKey = NameKey.From(name),
                Category = i.Category,
                BaseUnitId = unit.Id,
                Notes = i.Notes,
            });
        }

        await db.SaveChangesAsync();
        logger.LogInformation("Seeded catalog: {Suppliers} suppliers, {Ingredients} ingredients.",
            seed.Suppliers?.Count ?? 0, seed.Ingredients?.Count ?? 0);
    }
}
