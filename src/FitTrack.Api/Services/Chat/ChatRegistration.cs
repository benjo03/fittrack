namespace FitTrack.Api.Services.Chat;

public static class ChatRegistration
{
    public static IServiceCollection AddFitTrackChat(this IServiceCollection services)
    {
        services.AddScoped<IChatService, ChatService>();
        services.AddSingleton<IChatPusher, SignalRChatPusher>();
        return services;
    }
}
