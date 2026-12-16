using Microsoft.AspNetCore.Identity;

namespace Monitorizare.Server.Auth;

/// <summary>Contul unic de administrator, citit din configurare (Admin:User / Admin:PasswordHash).</summary>
public static class AdminAuth
{
    private static readonly PasswordHasher<string> Hasher = new();

    public static string HashPassword(string password) => Hasher.HashPassword("admin", password);

    public static bool Verify(IConfiguration cfg, string user, string password)
    {
        var expectedUser = cfg["Admin:User"];
        var hash = cfg["Admin:PasswordHash"];
        if (string.IsNullOrEmpty(expectedUser) || string.IsNullOrEmpty(hash)) return false;
        if (!string.Equals(user, expectedUser, StringComparison.Ordinal)) return false;
        return Hasher.VerifyHashedPassword("admin", hash, password) != PasswordVerificationResult.Failed;
    }
}
