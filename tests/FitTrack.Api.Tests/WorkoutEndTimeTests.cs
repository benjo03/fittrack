using System.Net;
using System.Text.Json;
using FitTrack.Api.Constants;
using FitTrack.Api.Data.Seeding;
using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;
using Microsoft.EntityFrameworkCore;

namespace FitTrack.Api.Tests;

public class WorkoutEndTimeTests
{
    private const int ThresholdMinutes = 180;

    private sealed record Session(TestApp App, string Client, string Client2, string Trainer, int ExerciseId) : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => App.DisposeAsync();
    }

    private static async Task<Session> StartAsync()
    {
        var app = await TestApp.StartAsync();
        await app.WithDbAsync(context => RoleSeeder.SeedAsync(context, CancellationToken.None));

        var client = await app.RegisterAsync("client1");
        var client2 = await app.RegisterAsync("client2");
        var trainer = await app.RegisterAsync("trainer1", "trainer");

        var exerciseId = 0;
        await app.WithDbAsync(async context =>
        {
            var exercise = new Exercise
            {
                Name = "Čučanj",
                MuscleGroup = new MuscleGroup { Name = "Noge" },
                EquipmentType = new EquipmentType { Name = "Šipka" },
            };
            context.Exercises.Add(exercise);
            await context.SaveChangesAsync();
            exerciseId = exercise.Id;
        });

        return new Session(app, client, client2, trainer, exerciseId);
    }

    // A workout in progress with one set, started and (optionally) completed the given number of minutes ago.
    private static async Task<int> ActiveAsync(Session session, int startedMinutesAgo, int? completedMinutesAgo)
    {
        using var started = await session.App.SendAsync(HttpMethod.Post, ApiRoutes.Workouts, session.Client, new { });
        Assert.Equal(HttpStatusCode.Created, started.StatusCode);
        var id = (await started.ReadJsonAsync()).GetProperty("id").GetInt32();

        using var added = await session.App.SendAsync(
            HttpMethod.Post, $"{ApiRoutes.Workouts}/{id}/exercises", session.Client, new { exerciseId = session.ExerciseId });
        var logExerciseId = (await added.ReadJsonAsync()).GetProperty("exercises")[0].GetProperty("id").GetInt32();
        using var set = await session.App.SendAsync(
            HttpMethod.Post,
            $"{ApiRoutes.Workouts}/{id}/exercises/{logExerciseId}/sets",
            session.Client,
            new { setType = nameof(SetType.Normal), weightKg = 60, reps = 8 });
        Assert.Equal(HttpStatusCode.OK, set.StatusCode);

        await session.App.WithDbAsync(async context =>
        {
            var now = DateTime.UtcNow;
            var log = await context.WorkoutLogs.Include(item => item.Exercises).ThenInclude(item => item.Sets).SingleAsync(item => item.Id == id);
            log.StartedAt = now.AddMinutes(-startedMinutesAgo);
            log.Exercises.Single().Sets.Single().CompletedAt = completedMinutesAgo is { } minutes ? now.AddMinutes(-minutes) : null;
            await context.SaveChangesAsync();
        });
        return id;
    }

    private static async Task<int> FinishedAsync(Session session)
    {
        var id = await ActiveAsync(session, 120, 90);
        using var response = await FinishAsync(session, id, new { });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return id;
    }

    private static Task<HttpResponseMessage> FinishAsync(Session session, int id, object body) =>
        session.App.SendAsync(HttpMethod.Post, $"{ApiRoutes.Workouts}/{id}/finish", session.Client, body);

    private static Task<HttpResponseMessage> EditAsync(Session session, int id, object body, string? token = null) =>
        session.App.SendAsync(HttpMethod.Put, $"{ApiRoutes.Workouts}/{id}/end-time", token ?? session.Client, body);

    private static async Task<WorkoutLog> LogAsync(Session session, int id)
    {
        WorkoutLog? log = null;
        await session.App.WithDbAsync(async context => log = await context.WorkoutLogs
            .AsNoTracking()
            .Include(item => item.Exercises).ThenInclude(item => item.Sets)
            .SingleAsync(item => item.Id == id));
        return log!;
    }

    private static DateTime CompletedAt(WorkoutLog log) => log.Exercises.Single().Sets.Single().CompletedAt!.Value;

    private static void AssertJustNow(DateTime? value) =>
        Assert.True((DateTime.UtcNow - value!.Value).Duration() < TimeSpan.FromMinutes(1));

    private static async Task<string> FieldErrorAsync(HttpResponseMessage response, string field)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        return (await response.ReadJsonAsync()).GetProperty("errors").GetProperty(field)[0].GetString()!;
    }

    // ---------- finish ----------

    [Fact]
    public async Task Finishing_now_leaves_the_audit_columns_empty()
    {
        await using var session = await StartAsync();
        var id = await ActiveAsync(session, 120, 90);

        using var response = await FinishAsync(session, id, new { endMode = nameof(WorkoutEndMode.Now) });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var log = await LogAsync(session, id);
        AssertJustNow(log.EndedAt);
        Assert.Null(log.OriginalEndedAt);
        Assert.Null(log.EndAdjustedAt);
    }

    [Fact]
    public async Task Finishing_at_the_last_set_keeps_the_moment_of_finishing_as_the_original()
    {
        await using var session = await StartAsync();
        var id = await ActiveAsync(session, 400, 300);

        using var response = await FinishAsync(session, id, new { endMode = nameof(WorkoutEndMode.LastSet) });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var log = await LogAsync(session, id);
        Assert.Equal(CompletedAt(log), log.EndedAt);
        AssertJustNow(log.OriginalEndedAt);
        AssertJustNow(log.EndAdjustedAt);
    }

    [Fact]
    public async Task Finishing_at_a_chosen_time_stores_it_with_the_original()
    {
        await using var session = await StartAsync();
        var id = await ActiveAsync(session, 400, 300);
        var chosen = DateTime.UtcNow.AddMinutes(-240);

        using var response = await FinishAsync(session, id, new { endMode = nameof(WorkoutEndMode.Custom), endedAt = chosen });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var log = await LogAsync(session, id);
        Assert.Equal(chosen, log.EndedAt);
        AssertJustNow(log.OriginalEndedAt);
        AssertJustNow(log.EndAdjustedAt);
    }

    [Fact]
    public async Task The_last_set_mode_without_a_completed_set_is_refused()
    {
        await using var session = await StartAsync();
        var id = await ActiveAsync(session, 400, null);

        using var response = await FinishAsync(session, id, new { endMode = nameof(WorkoutEndMode.LastSet) });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(WorkoutMessages.NoCompletedSet, (await response.ReadJsonAsync()).GetProperty("detail").GetString());
        Assert.Equal(WorkoutLogStatus.InProgress, (await LogAsync(session, id)).Status);
    }

    [Fact]
    public async Task The_end_time_goes_with_the_chosen_time_mode_only()
    {
        await using var session = await StartAsync();
        var id = await ActiveAsync(session, 120, 90);
        var endedAt = DateTime.UtcNow.AddMinutes(-60);

        using var missing = await FinishAsync(session, id, new { endMode = nameof(WorkoutEndMode.Custom) });
        Assert.Equal(WorkoutMessages.EndedAtRequired, await FieldErrorAsync(missing, "endedAt"));

        // The shape used before the end mode existed.
        using var withoutMode = await FinishAsync(session, id, new { endedAt });
        Assert.Equal(WorkoutMessages.EndedAtOnlyCustom, await FieldErrorAsync(withoutMode, "endedAt"));

        using var lastSet = await FinishAsync(session, id, new { endMode = nameof(WorkoutEndMode.LastSet), endedAt });
        Assert.Equal(WorkoutMessages.EndedAtOnlyCustom, await FieldErrorAsync(lastSet, "endedAt"));

        using var unknown = await FinishAsync(session, id, new { endMode = "Later" });
        Assert.Equal(HttpStatusCode.BadRequest, unknown.StatusCode);

        Assert.Equal(WorkoutLogStatus.InProgress, (await LogAsync(session, id)).Status);
    }

    // ---------- edit from history ----------

    [Fact]
    public async Task Editing_the_end_time_keeps_the_first_original()
    {
        await using var session = await StartAsync();
        var id = await FinishedAsync(session);
        var first = (await LogAsync(session, id)).EndedAt;

        using var edited = await EditAsync(session, id, new { endedAt = DateTime.UtcNow.AddMinutes(-60) });
        Assert.Equal(HttpStatusCode.OK, edited.StatusCode);
        var afterFirst = await LogAsync(session, id);
        Assert.Equal(first, afterFirst.OriginalEndedAt);
        AssertJustNow(afterFirst.EndAdjustedAt);

        var second = DateTime.UtcNow.AddMinutes(-30);
        using var again = await EditAsync(session, id, new { endedAt = second });
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        var afterSecond = await LogAsync(session, id);
        Assert.Equal(second, afterSecond.EndedAt);
        Assert.Equal(first, afterSecond.OriginalEndedAt);
    }

    [Fact]
    public async Task An_unchanged_end_time_writes_nothing()
    {
        await using var session = await StartAsync();
        var id = await FinishedAsync(session);
        var before = await LogAsync(session, id);

        using var response = await EditAsync(session, id, new { endedAt = before.EndedAt });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var after = await LogAsync(session, id);
        Assert.Equal(before.EndedAt, after.EndedAt);
        Assert.Null(after.OriginalEndedAt);
        Assert.Null(after.EndAdjustedAt);
    }

    [Fact]
    public async Task An_edited_end_time_follows_the_same_rules_as_a_finish()
    {
        await using var session = await StartAsync();
        var id = await FinishedAsync(session);
        var before = (await LogAsync(session, id)).EndedAt;

        async Task<string> ErrorForAsync(object body)
        {
            using var response = await EditAsync(session, id, body);
            return await FieldErrorAsync(response, "endedAt");
        }

        Assert.Equal(WorkoutMessages.EndedAtNotAfterStart, await ErrorForAsync(new { endedAt = DateTime.UtcNow.AddMinutes(-130) }));
        Assert.Equal(WorkoutMessages.EndedAtBeforeLastSet, await ErrorForAsync(new { endedAt = DateTime.UtcNow.AddMinutes(-100) }));
        Assert.Equal(WorkoutMessages.EndedAtInFuture, await ErrorForAsync(new { endedAt = DateTime.UtcNow.AddMinutes(10) }));
        Assert.Equal(WorkoutMessages.EndedAtRequired, await ErrorForAsync(new { }));
        Assert.Equal(before, (await LogAsync(session, id)).EndedAt);
    }

    [Fact]
    public async Task Only_the_owner_edits_the_end_time_of_a_completed_workout()
    {
        await using var session = await StartAsync();
        var id = await FinishedAsync(session);
        var body = new { endedAt = DateTime.UtcNow.AddMinutes(-60) };

        using var other = await EditAsync(session, id, body, session.Client2);
        Assert.Equal(HttpStatusCode.NotFound, other.StatusCode);
        using var trainer = await EditAsync(session, id, body, session.Trainer);
        Assert.Equal(HttpStatusCode.Forbidden, trainer.StatusCode);
        using var anonymous = await session.App.SendAsync(HttpMethod.Put, $"{ApiRoutes.Workouts}/{id}/end-time", null, body);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        using var unknown = await EditAsync(session, id + 1000, body);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Null((await LogAsync(session, id)).EndAdjustedAt);

        var active = await ActiveAsync(session, 120, 90);
        using var inProgress = await EditAsync(session, active, body);
        Assert.Equal(HttpStatusCode.Conflict, inProgress.StatusCode);
        Assert.Equal(WorkoutMessages.EndTimeOnlyCompleted, (await inProgress.ReadJsonAsync()).GetProperty("detail").GetString());

        using var discard = await session.App.SendAsync(HttpMethod.Post, $"{ApiRoutes.Workouts}/{active}/discard", session.Client);
        Assert.Equal(HttpStatusCode.OK, discard.StatusCode);
        using var discarded = await EditAsync(session, active, body);
        Assert.Equal(HttpStatusCode.Conflict, discarded.StatusCode);
    }

    // ---------- forgotten flag ----------

    [Theory]
    [InlineData(ThresholdMinutes - 1, null, false)]
    [InlineData(ThresholdMinutes + 1, null, true)]
    [InlineData(600, ThresholdMinutes - 1, false)]
    [InlineData(600, ThresholdMinutes + 1, true)]
    public async Task A_workout_is_forgotten_after_the_threshold_without_activity(int startedMinutesAgo, int? completedMinutesAgo, bool expected)
    {
        await using var session = await StartAsync();
        await ActiveAsync(session, startedMinutesAgo, completedMinutesAgo);

        using var response = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.Workouts}/active", session.Client);

        Assert.Equal(expected, (await response.ReadJsonAsync()).GetProperty("isForgotten").GetBoolean());
    }

    [Fact]
    public async Task A_finished_workout_is_never_forgotten()
    {
        await using var session = await StartAsync();
        var id = await ActiveAsync(session, 600, 500);

        using var response = await FinishAsync(session, id, new { endMode = nameof(WorkoutEndMode.LastSet) });

        Assert.Equal(JsonValueKind.False, (await response.ReadJsonAsync()).GetProperty("isForgotten").ValueKind);
    }
}
