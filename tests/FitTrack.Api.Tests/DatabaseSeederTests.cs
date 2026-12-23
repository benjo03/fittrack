using System.Net;
using FitTrack.Api.Constants;
using FitTrack.Api.Data.Seeding;
using FitTrack.Api.Entities.Enums;
using FitTrack.Api.Options;
using FitTrack.Api.Services.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace FitTrack.Api.Tests;

public sealed class DatabaseSeederTests : IDisposable
{
    private readonly string _uploads = Path.Combine(Path.GetTempPath(), $"fittrack-seed-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_uploads))
        {
            Directory.Delete(_uploads, recursive: true);
        }
    }

    private async Task SeedAsync(TestApp app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var seeder = new DatabaseSeeder(
            scope.ServiceProvider.GetRequiredService<FitTrack.Api.Data.FitTrackDbContext>(),
            new PasswordService(),
            Microsoft.Extensions.Options.Options.Create(new UploadOptions { Path = _uploads, MaxSizeBytes = 1 }),
            Microsoft.Extensions.Options.Options.Create(new PaymentOptions { Currency = "bam" }),
            NullLogger<DatabaseSeeder>.Instance);
        await seeder.SeedAsync(CancellationToken.None);
    }

    [Fact]
    public async Task Seeding_twice_creates_no_duplicates()
    {
        await using var app = await TestApp.StartAsync();

        await SeedAsync(app);
        await SeedAsync(app);

        await app.WithDbAsync(async context =>
        {
            Assert.Equal(AppRoles.All.Count, await context.Roles.CountAsync());
            Assert.Equal(SeedCatalog.SplitTypes.Count, await context.SplitTypes.CountAsync());
            Assert.Equal(SeedCatalog.MuscleGroups.Count, await context.MuscleGroups.CountAsync());
            Assert.Equal(SeedCatalog.EquipmentTypes.Count, await context.EquipmentTypes.CountAsync());
            Assert.Equal(67, await context.Exercises.CountAsync());
            Assert.Equal(13, await context.Users.CountAsync());
            Assert.Equal(6, await context.TrainerVerifications.CountAsync());
        });
    }

    [Fact]
    public async Task A_renamed_reference_record_is_not_added_again()
    {
        await using var app = await TestApp.StartAsync();
        await SeedAsync(app);
        await app.WithDbAsync(async context =>
        {
            (await context.MuscleGroups.SingleAsync(group => group.Name == "Grudi")).Name = "Prsa";
            await context.SaveChangesAsync();
        });

        await SeedAsync(app);

        await app.WithDbAsync(async context =>
        {
            Assert.False(await context.MuscleGroups.AnyAsync(group => group.Name == "Grudi"));
            Assert.Equal(SeedCatalog.MuscleGroups.Count, await context.MuscleGroups.CountAsync());
        });
    }

    [Fact]
    public async Task Every_active_demo_account_logs_in_and_the_deactivated_one_does_not()
    {
        await using var app = await TestApp.StartAsync();
        await SeedAsync(app);

        foreach (var account in SeedAccounts.All)
        {
            using var response = await app.LoginAsync(account.Username, SeedAccounts.Password);

            Assert.Equal(account.IsActive ? HttpStatusCode.OK : HttpStatusCode.BadRequest, response.StatusCode);
            if (account.IsActive)
            {
                var user = (await response.ReadJsonAsync()).GetProperty("user");
                Assert.Equal(account.Role, user.GetProperty("role").GetString());
            }
        }
    }

    [Fact]
    public async Task Trainer_verifications_match_their_status()
    {
        await using var app = await TestApp.StartAsync();

        await SeedAsync(app);

        await app.WithDbAsync(async context =>
        {
            var verifications = await context.TrainerVerifications
                .Include(verification => verification.Trainer)
                .Include(verification => verification.ReviewedBy)
                .ToDictionaryAsync(verification => verification.Trainer.Username);

            Assert.Equal(TrainerVerificationStatus.Verified, verifications["trainer"].Status);
            Assert.Equal(SeedAccounts.ReviewerUsername, verifications["trainer2"].ReviewedBy!.Username);
            Assert.Null(verifications["trainer_pending"].ReviewedAt);
            Assert.Equal(TrainerVerificationStatus.Rejected, verifications["trainer_rejected"].Status);
            Assert.False(string.IsNullOrWhiteSpace(verifications["trainer_rejected"].RejectionReason));
        });
    }

    [Fact]
    public async Task Every_exercise_and_account_image_is_copied_to_uploads()
    {
        await using var app = await TestApp.StartAsync();

        await SeedAsync(app);

        await app.WithDbAsync(async context =>
        {
            var paths = await context.Exercises.Select(exercise => exercise.ImagePath!)
                .Concat(context.Users.Select(user => user.ProfileImagePath!))
                .ToListAsync();

            Assert.Equal(80, paths.Distinct().Count());
            Assert.All(paths, path => Assert.True(File.Exists(Path.Combine(_uploads, path)), path));
        });
    }

    [Fact]
    public async Task A_replaced_seed_image_is_copied_again_and_other_files_are_kept()
    {
        var source = Path.Combine(_uploads, "source");
        var target = Path.Combine(_uploads, "target");
        Directory.CreateDirectory(source);
        Directory.CreateDirectory(target);
        await File.WriteAllBytesAsync(Path.Combine(source, "a.png"), [1, 2, 3]);
        await File.WriteAllBytesAsync(Path.Combine(target, "a.png"), [9]);
        await File.WriteAllBytesAsync(Path.Combine(target, "uploaded.png"), [7]);

        await SeedImageCopier.CopyAsync(source, target, CancellationToken.None);

        Assert.Equal(new byte[] { 1, 2, 3 }, await File.ReadAllBytesAsync(Path.Combine(target, "a.png")));
        Assert.Equal(new byte[] { 7 }, await File.ReadAllBytesAsync(Path.Combine(target, "uploaded.png")));
    }
}
