using System.Threading.RateLimiting;
using LeavenOps.Api.Shared.Persistence;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace LeavenOps.Api.Modules.Auth;

public static class AuthSetup
{
    public static IServiceCollection AddLeavenOpsAuth(this IServiceCollection services, IConfiguration config)
    {
        services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();

        services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
            .AddCookie(options =>
            {
                options.Cookie.Name = config["Auth:CookieName"] ?? "leavenops.auth";
                options.Cookie.HttpOnly = true;
                options.Cookie.SameSite = SameSiteMode.Strict;
                options.Cookie.SecurePolicy = config.GetValue("Auth:RequireSecureCookie", true)
                    ? CookieSecurePolicy.Always
                    : CookieSecurePolicy.SameAsRequest;
                options.ExpireTimeSpan = TimeSpan.FromHours(config.GetValue("Auth:SessionHours", 12));
                options.SlidingExpiration = true;

                // An API answers with status codes instead of redirecting to a login page.
                options.Events.OnRedirectToLogin = ctx =>
                {
                    ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    return Task.CompletedTask;
                };
                options.Events.OnRedirectToAccessDenied = ctx =>
                {
                    ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
                    return Task.CompletedTask;
                };

                // A deactivated user loses access immediately, not when the cookie expires.
                options.Events.OnValidatePrincipal = async ctx =>
                {
                    var userId = ctx.Principal is null ? null : AuthClaims.GetUserId(ctx.Principal);
                    var db = ctx.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
                    var user = userId is null
                        ? null
                        : await db.Users.AsNoTracking()
                            .Where(u => u.Id == userId)
                            .Select(u => new { u.IsActive, u.Role })
                            .SingleOrDefaultAsync();

                    if (user is null || !user.IsActive || !ctx.Principal!.IsInRole(user.Role))
                    {
                        ctx.RejectPrincipal();
                    }
                };
            });

        services.AddAuthorizationBuilder()
            .AddPolicy(AuthPolicies.AdminOnly, policy => policy.RequireRole(UserRole.Admin));

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(AuthController.LoginRateLimitPolicy, http =>
                RateLimitPartition.GetFixedWindowLimiter(
                    http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = config.GetValue("Auth:LoginAttemptsPerMinute", 5),
                        Window = TimeSpan.FromMinutes(1),
                    }));
        });

        return services;
    }
}
