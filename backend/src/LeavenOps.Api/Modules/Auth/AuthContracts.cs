namespace LeavenOps.Api.Modules.Auth;

public record LoginRequest(string? Email, string? Password);

public record CreateUserRequest(string? Name, string? Email, string? Password, string? Role);

public record UserResponse(Guid Id, string Name, string Email, string Role, bool IsActive)
{
    public static UserResponse From(User user) =>
        new(user.Id, user.Name, user.Email, user.Role, user.IsActive);
}
