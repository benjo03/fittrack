namespace FitTrack.Api.Constants;

public static class ValidationRules
{
    public const int UsernameMinLength = 3;
    public const int UsernameMaxLength = FieldLengths.Username;
    public const string UsernamePattern = @"^[\p{L}\p{Nd}._-]+$";
    public const string EmailPattern = @"^[^@\s]+@[^@\s]+\.[^@\s]+$";

    // 6 to 15 digits with an optional leading plus and single spaces between digits.
    public const string PhonePattern = @"^\+?(?:[0-9] ?){5,14}[0-9]$";

    // Applies to new passwords only, never to the login request.
    public const string PasswordPattern = @"^(?=.*\p{L})(?=.*\d).{8,100}$";
    public const int PasswordMaxLength = 100;

    public const string ResetCodePattern = "^[0-9]{6}$";

    public const int MinAgeYears = 13;
    public const int MaxAgeYears = 100;
    public const int MinHeightCm = 100;
    public const int MaxHeightCm = 250;
}
