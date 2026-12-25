using System.Security.Cryptography;
using System.Text;

namespace My_Life_Admin.Services;

// Identifies the current password without revealing its hash. Changing the password changes the stamp,
// which ends all sessions and makes earlier reset links invalid.
public static class PasswordStamp
{
    public const string ClaimType = "pwd_stamp";

    public static string Create(string passwordHash, string signingKey) =>
        Convert.ToHexString(HMACSHA256.HashData(
            Encoding.UTF8.GetBytes(signingKey),
            Encoding.UTF8.GetBytes(passwordHash)));

    public static bool Matches(string? stamp, string? passwordHash, string signingKey) =>
        stamp is not null &&
        passwordHash is not null &&
        CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(stamp),
            Encoding.UTF8.GetBytes(Create(passwordHash, signingKey)));
}
