using FitTrack.Api.Services.Files;

namespace FitTrack.Api.Services.Exercises;

public static class ExerciseRegistration
{
    public static IServiceCollection AddFitTrackExercises(this IServiceCollection services)
    {
        services.AddScoped<IExerciseService, ExerciseService>();
        services.AddSingleton<IImageStorage, ImageStorage>();
        return services;
    }
}
