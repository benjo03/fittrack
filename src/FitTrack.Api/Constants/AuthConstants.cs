namespace FitTrack.Api.Constants;

public static class AuthConstants
{
    public const int SaltSizeBytes = 16;
    public const int HashSizeBytes = 32;
    public const int Pbkdf2Iterations = 210_000;

    public const string TokenVersionClaim = "token_version";
    public const string HubAccessTokenParameter = "access_token";

    public const int ClockSkewSeconds = 30;
    public const int TokenStateCacheSeconds = 60;
}
