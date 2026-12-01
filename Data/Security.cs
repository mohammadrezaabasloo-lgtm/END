using System.Security.Cryptography;
namespace WallcretePM.Data;
public static class Security
{
    // PBKDF2-SHA256 with a random salt. Stored format: iterations.salt.hash
    public static string PasswordHash(string password)
    {
        byte[] salt = RandomNumberGenerator.GetBytes(16);
        byte[] hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, 210_000, HashAlgorithmName.SHA256, 32);
        return $"210000.{Convert.ToBase64String(salt)}.{Convert.ToBase64String(hash)}";
    }
    public static bool Verify(string password, string stored)
    {
        try {
            var p=stored.Split('.'); int iterations=int.Parse(p[0]);
            var salt=Convert.FromBase64String(p[1]); var expected=Convert.FromBase64String(p[2]);
            var actual=Rfc2898DeriveBytes.Pbkdf2(password,salt,iterations,HashAlgorithmName.SHA256,expected.Length);
            return CryptographicOperations.FixedTimeEquals(actual,expected);
        } catch { return false; }
    }
}
