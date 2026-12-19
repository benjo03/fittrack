namespace FitTrack.Api.Services.ReferenceData;

public static class ReferenceDataRegistration
{
    public static IServiceCollection AddFitTrackReferenceData(this IServiceCollection services)
    {
        services.AddScoped<IMuscleGroupService, MuscleGroupService>();
        services.AddScoped<IEquipmentTypeService, EquipmentTypeService>();
        services.AddScoped<ISplitTypeService, SplitTypeService>();
        return services;
    }
}
