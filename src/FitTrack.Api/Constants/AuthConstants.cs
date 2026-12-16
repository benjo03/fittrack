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

    // Reset codes are six digits, from 000000 to 999999.
    public const int ResetCodeUpperBound = 1_000_000;
    public const string ResetCodeFormat = "D6";
    public const int ResetCodeMaxAttempts = 5;
    public const int ResetRequestIntervalSeconds = 60;
    public const int ResetCodeLimitPerWindow = 10;
    public const int ResetCodeLimitWindowHours = 24;
    public const int EmailPublishTimeoutSeconds = 5;
}
