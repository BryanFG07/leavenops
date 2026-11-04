using LeavenOps.Api.Shared.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LeavenOps.Api.Modules.Auth;

[ApiController]
[Route("api/users")]
[Authorize(Policy = AuthPolicies.AdminOnly)]
public class UsersController(AppDbContext db, IPasswordHasher<User> hasher) : ControllerBase
{
    // GET /api/users
    [HttpGet]
    public async Task<IEnumerable<UserResponse>> Index()
    {
        var users = await db.Users.AsNoTracking().OrderBy(u => u.Name).ToListAsync();
        return users.Select(UserResponse.From);
    }

    // POST /api/users
    [HttpPost]
    public async Task<ActionResult<UserResponse>> Store(CreateUserRequest request)
    {
        var name = request.Name?.Trim() ?? string.Empty;
        var email = string.IsNullOrWhiteSpace(request.Email) ? string.Empty : Auth.User.NormalizeEmail(request.Email);

        if (name.Length == 0) ModelState.AddModelError("name", "required");
        else if (name.Length > 100) ModelState.AddModelError("name", "too_long");

        if (email.Length == 0) ModelState.AddModelError("email", "required");
        else if (!email.Contains('@') || email.Length > 254) ModelState.AddModelError("email", "invalid_email");

        if (string.IsNullOrEmpty(request.Password)) ModelState.AddModelError("password", "required");
        else if (request.Password.Length < Auth.User.MinPasswordLength) ModelState.AddModelError("password", "too_short");

        if (!UserRole.IsValid(request.Role)) ModelState.AddModelError("role", "invalid_role");

        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        if (await db.Users.AnyAsync(u => u.Email == email))
        {
            return Conflict(new { error = "email_taken" });
        }

        var user = new User { Name = name, Email = email, Role = request.Role! };
        user.PasswordHash = hasher.HashPassword(user, request.Password!);
        db.Users.Add(user);
        await db.SaveChangesAsync();

        return Created($"/api/users/{user.Id}", UserResponse.From(user));
    }
}
