namespace LeavenOps.Api.Modules.Auth;

public static class UserRole
{
    public const string Admin = "admin";
    public const string Cashier = "cashier";

    public static readonly IReadOnlyList<string> All = [Admin, Cashier];

    public static bool IsValid(string? role) => role is not null && All.Contains(role);
}
