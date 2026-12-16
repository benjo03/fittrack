using System.Security.Claims;
using System.Security.Cryptography;
using FitTrack.Api.Constants;
using FitTrack.Api.Options;
using FitTrack.Api.Services.Auth;
using Microsoft.IdentityModel.JsonWebTokens;

namespace FitTrack.Api.Tests;

public class PasswordAndTokenServiceTests
{
    private readonly PasswordService _passwords = new();

    [Fact]
    public void A_password_verifies_only_against_its_own_hash()
    {
        var hashed = _passwords.Hash("Secret123");

        Assert.True(_passwords.Verify("Secret123", hashed.Hash, hashed.Salt));
        Assert.False(_passwords.Verify("secret123", hashed.Hash, hashed.Salt));
    }

    [Fact]
    public void Every_hash_gets_a_new_random_salt()
    {
        var first = _passwords.Hash("Secret123");
        var second = _passwords.Hash("Secret123");

        Assert.NotEqual(first.Salt, second.Salt);
        Assert.NotEqual(first.Hash, second.Hash);
        Assert.Equal(AuthConstants.SaltSizeBytes, Convert.FromBase64String(first.Salt).Length);
    }

    [Fact]
    public void The_hash_is_pbkdf2_sha256_with_the_configured_iterations()
    {
        var hashed = _passwords.Hash("Secret123");

        var expected = Rfc2898DeriveBytes.Pbkdf2(
            "Secret123",
            Convert.FromBase64String(hashed.Salt),
            AuthConstants.Pbkdf2Iterations,
            HashAlgorithmName.SHA256,
            AuthConstants.HashSizeBytes);

        Assert.True(AuthConstants.Pbkdf2Iterations >= 210_000);
        Assert.Equal(Convert.ToBase64String(expected), hashed.Hash);
    }

    [Fact]
    public void Token_carries_id_role_version_issuer_audience_and_expiry()
    {
        var service = new TokenService(Microsoft.Extensions.Options.Options.Create(new JwtOptions
        {
            Key = new string('k', JwtOptions.MinKeyLength),
            Issuer = "issuer",
            Audience = "audience",
            ExpiryMinutes = 120,
        }));

        var token = service.Create(7, AppRoles.Trainer, 3);
        var parsed = new JsonWebTokenHandler().ReadJsonWebToken(token.Value);

        Assert.Equal("7", parsed.GetClaim(ClaimTypes.NameIdentifier).Value);
        Assert.Equal(AppRoles.Trainer, parsed.GetClaim(ClaimTypes.Role).Value);
        Assert.Equal("3", parsed.GetClaim(AuthConstants.TokenVersionClaim).Value);
        Assert.Equal("issuer", parsed.Issuer);
        Assert.Equal("audience", Assert.Single(parsed.Audiences));
        Assert.InRange(token.ExpiresAtUtc, DateTime.UtcNow.AddMinutes(119), DateTime.UtcNow.AddMinutes(121));
    }
}
