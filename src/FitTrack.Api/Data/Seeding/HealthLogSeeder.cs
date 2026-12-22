using FitTrack.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace FitTrack.Api.Data.Seeding;

// Demo health logs of the main client: enough days for the data-driven recommendation.
public static class HealthLogSeeder
{
    public const string Username = "client";
    public const int Days = 34;

    private const decimal StartWeightKg = 82.6m;
    private const decimal WeightStepKg = 0.05m;
    private const int BaseCalories = 2300;

    private static readonly decimal[] WeightWobble = [0.2m, -0.1m, 0m, 0.1m, -0.2m, 0.1m, -0.1m];
    private static readonly int[] CalorieWobble = [0, 120, -80, 40, -120, 200, -60];

    // Only while the account has no entry at all, ending yesterday so that today is free to enter by hand.
    public static async Task SeedAsync(FitTrackDbContext context, CancellationToken cancellationToken)
    {
        var client = await context.Users
            .Where(user => user.Username == Username)
            .Select(user => new { user.Id })
            .SingleOrDefaultAsync(cancellationToken);
        if (client is null || await context.HealthLogs.AnyAsync(log => log.UserId == client.Id, cancellationToken))
        {
            return;
        }

        var first = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-Days);
        context.HealthLogs.AddRange(Enumerable.Range(0, Days).Select(day => new HealthLog
        {
            UserId = client.Id,
            Date = first.AddDays(day),
            WeightKg = StartWeightKg - day * WeightStepKg + WeightWobble[day % WeightWobble.Length],
            CaloriesKcal = BaseCalories + CalorieWobble[day % CalorieWobble.Length],
        }));
        await context.SaveChangesAsync(cancellationToken);
    }
}
