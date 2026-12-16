namespace FitTrack.Api.Constants;

// The only place where role names are written. The seed and the [Authorize] attributes both use them.
public static class AppRoles
{
    public const string Admin = "Admin";
    public const string Trainer = "Trainer";
    public const string Client = "Client";

    public static readonly IReadOnlyList<string> All = [Admin, Trainer, Client];
}
