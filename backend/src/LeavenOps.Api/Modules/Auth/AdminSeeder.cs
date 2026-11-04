using LeavenOps.Api.Shared.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace LeavenOps.Api.Modules.Auth;

// Creates the first admin from configuration when the users table is empty.
public static class AdminSeeder
{
    public static async Task SeedAsync(IServiceProvider services, IConfiguration config, ILogger logger)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        if (await db.Users.AnyAsync()) return;

        var name = config["Seed:Admin:Name"];
        var email = config["Seed:Admin:Email"];
        var password = config["Seed:Admin:Password"];

        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrEmpty(password))
        {
            logger.LogWarning("No users exist and Seed:Admin is not configured; nobody can log in yet.");
            return;
        }

        if (password.Length < User.MinPasswordLength)
        {
            throw new InvalidOperationException($"Seed:Admin:Password must have at least {User.MinPasswordLength} characters.");
        }

        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>();
        var admin = new User
        {
            Name = string.IsNullOrWhiteSpace(name) ? "Administrador" : name.Trim(),
            Email = User.NormalizeEmail(email),
            Role = UserRole.Admin,
        };
        admin.PasswordHash = hasher.HashPassword(admin, password);
        db.Users.Add(admin);
        await db.SaveChangesAsync();

        logger.LogInformation("Seeded initial admin user {Email}.", admin.Email);
    }
}
