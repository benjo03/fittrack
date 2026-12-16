using System.Security.Cryptography;
using FitTrack.Api.Constants;

namespace FitTrack.Api.Services.Auth;

public sealed class PasswordService : IPasswordService
{
    public HashedPassword Hash(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(AuthConstants.SaltSizeBytes);
        return new HashedPassword(Convert.ToBase64String(Derive(password, salt)), Convert.ToBase64String(salt));
    }

    public bool Verify(string password, string hash, string salt) =>
        CryptographicOperations.FixedTimeEquals(
            Derive(password, Convert.FromBase64String(salt)),
            Convert.FromBase64String(hash));

    private static byte[] Derive(string password, byte[] salt) =>
        Rfc2898DeriveBytes.Pbkdf2(
            password,
            salt,
            AuthConstants.Pbkdf2Iterations,
            HashAlgorithmName.SHA256,
            AuthConstants.HashSizeBytes);
}
