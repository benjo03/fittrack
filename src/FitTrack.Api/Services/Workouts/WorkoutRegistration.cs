namespace FitTrack.Api.Services.Workouts;

public static class WorkoutRegistration
{
    public static IServiceCollection AddFitTrackWorkouts(this IServiceCollection services)
    {
        services.AddScoped<IWorkoutStateMachine, WorkoutStateMachine>();
        services.AddScoped<IWorkoutService, WorkoutService>();
        return services;
    }
}
