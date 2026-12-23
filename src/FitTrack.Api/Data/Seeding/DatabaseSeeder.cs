using FitTrack.Api.Options;
using FitTrack.Api.Services.Auth;
using Microsoft.Extensions.Options;

namespace FitTrack.Api.Data.Seeding;

// Runs every seeder. Safe to run on each start.
public sealed class DatabaseSeeder(
    FitTrackDbContext context,
    IPasswordService passwordService,
    IOptions<UploadOptions> uploadOptions,
    IOptions<PaymentOptions> paymentOptions,
    ILogger<DatabaseSeeder> logger)
{
    private static string ImageSourcePath => Path.Combine(AppContext.BaseDirectory, "SeedData", "Images");

    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        // The seeders save separately, so one transaction keeps the database part all or nothing.
        await using (var transaction = await context.Database.BeginTransactionAsync(cancellationToken))
        {
            await RoleSeeder.SeedAsync(context, cancellationToken);
            await CatalogSeeder.SeedAsync(context, cancellationToken);
            await UserSeeder.SeedAsync(context, passwordService, cancellationToken);
            await PlanSeeder.SeedAsync(context, cancellationToken);
            await NewsSeeder.SeedAsync(context, cancellationToken);
            await HealthLogSeeder.SeedAsync(context, cancellationToken);
            await ClientPlanSeeder.SeedAsync(context, paymentOptions.Value.Currency, cancellationToken);
            await WorkoutHistorySeeder.SeedAsync(context, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        await SeedImageCopier.CopyAsync(ImageSourcePath, uploadOptions.Value.Path, cancellationToken);
        logger.LogInformation("Database seed completed");
    }
}
