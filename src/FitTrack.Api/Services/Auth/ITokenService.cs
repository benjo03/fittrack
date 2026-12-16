namespace FitTrack.Api.Services.Auth;

public sealed record AccessToken(string Value, DateTime ExpiresAtUtc);

public interface ITokenService
{
    AccessToken Create(int userId, string role, int tokenVersion);
}
