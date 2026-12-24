namespace FitTrack.Api.Constants;

public static class NotificationConstants
{
    public const string HubPath = ApiRoutes.Hubs + "/notifications";
    public const string ReceivedMethod = "NotificationReceived";
    public const string GroupPrefix = "user-";
    public const int MaxRecordExercisesInBody = 5;

    public static string GroupFor(int userId) => GroupPrefix + userId;
}
