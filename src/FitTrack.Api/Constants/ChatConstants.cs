namespace FitTrack.Api.Constants;

public static class ChatConstants
{
    public const string HubPath = ApiRoutes.Hubs + "/chat";
    public const string ReceivedMethod = "MessageReceived";
    public const string ReadMethod = "MessagesRead";
    public const string GroupPrefix = "chat-";

    // The list shows a short start of the last message; the full text is in the history.
    public const int PreviewLength = 80;

    public static string GroupFor(int clientPlanId) => GroupPrefix + clientPlanId;
}
