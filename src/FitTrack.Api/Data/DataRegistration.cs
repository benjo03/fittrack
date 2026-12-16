using FitTrack.Api.Data.Seeding;
using FitTrack.Api.Options;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace FitTrack.Api.Data;

public static class DataRegistration
{
    public static IServiceCollection AddFitTrackData(this IServiceCollection services)
    {
        services.AddDbContext<FitTrackDbContext>((serviceProvider, options) =>
            options.UseSqlServer(serviceProvider.GetRequiredService<IOptions<DatabaseOptions>>().Value.ConnectionString));
        services.AddScoped<DatabaseSeeder>();
        services.AddHostedService<DatabaseMigrationService>();
        return services;
    }
}
