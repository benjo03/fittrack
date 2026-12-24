using System.Net;
using System.Text.Json;
using FitTrack.Api.Constants;
using FitTrack.Api.Data;
using FitTrack.Api.Data.Seeding;
using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;
using FitTrack.Api.Exceptions;
using FitTrack.Api.Services.Workouts;
using Microsoft.EntityFrameworkCore;

namespace FitTrack.Api.Tests;

public sealed partial class WorkoutTests
{
    private sealed record Session(
        TestApp App,
        string Client,
        string Client2,
        string Trainer,
        string Admin,
        int[] ExerciseIds,
        int MuscleGroupId,
        int EquipmentTypeId,
        int OwnWorkoutId,
        int OwnPlanId,
        int BoughtWorkoutId,
        int BoughtClientPlanId,
        int OtherOwnWorkoutId,
        int CatalogWorkoutId) : IAsyncDisposable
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
        await app.RegisterAsync("boss");

        var exerciseIds = new int[4];
        int muscleId = 0, equipmentId = 0, ownWorkout = 0, ownPlan = 0, boughtWorkout = 0, boughtClientPlan = 0, otherOwn = 0, catalogWorkout = 0;
        await app.WithDbAsync(async context =>
        {
            var admin = await context.Roles.SingleAsync(role => role.Name == AppRoles.Admin);
            (await context.Users.SingleAsync(user => user.Username == "boss")).RoleId = admin.Id;
            var trainerId = (await context.Users.SingleAsync(user => user.Username == "trainer1")).Id;
            var clientId = (await context.Users.SingleAsync(user => user.Username == "client1")).Id;
            var client2Id = (await context.Users.SingleAsync(user => user.Username == "client2")).Id;

            var split = new SplitType { Name = "Push / Pull / Legs" };
            var muscle = new MuscleGroup { Name = "Grudi" };
            var equipment = new EquipmentType { Name = "Šipka" };
            context.AddRange(split, muscle, equipment);
            await context.SaveChangesAsync();

            var exercises = new[] { "Potisak", "Zgib", "Čučanj", "Veslanje" }
                .Select(name => new Exercise { Name = name, MuscleGroupId = muscle.Id, EquipmentTypeId = equipment.Id })
                .ToList();
            context.Exercises.AddRange(exercises);
            await context.SaveChangesAsync();

            Plan NewPlan(string name, int? trainer, int? owner) => new()
            {
                Name = name,
                SplitTypeId = split.Id,
                TrainerId = trainer,
                OwnerClientId = owner,
                DurationWeeks = trainer is null ? null : 4,
                CreatedAt = DateTime.UtcNow,
                Workouts =
                [
                    new PlanWorkout
                    {
                        Name = "Dan A",
                        Order = 0,
                        Exercises =
                        [
                            new PlanExercise
                            {
                                ExerciseId = exercises[0].Id,
                                Order = 0,
                                Sets = [new PlanExerciseSet { Order = 0, TargetReps = 6, TargetRepsMax = 8, TargetRir = 2 }],
                            },
                            new PlanExercise
                            {
                                ExerciseId = exercises[1].Id,
                                Order = 1,
                                Sets = [new PlanExerciseSet { Order = 0, TargetReps = 10 }],
                            },
                        ],
                    },
                ],
            };

            var own = NewPlan("Moj plan", null, clientId);
            var otherOwnPlan = NewPlan("Tuđi plan", null, client2Id);
            var catalog = NewPlan("Katalog", trainerId, null);
            catalog.IsPublished = true;
            var copy = NewPlan("Katalog", trainerId, null);
            context.Plans.AddRange(own, otherOwnPlan, catalog, copy);
            await context.SaveChangesAsync();

            var clientPlan = new ClientPlan
            {
                ClientId = clientId,
                PlanId = catalog.Id,
                PersonalPlanId = copy.Id,
                Status = ClientPlanStatus.Confirmed,
                CreatedAt = DateTime.UtcNow,
            };
            context.ClientPlans.Add(clientPlan);
            await context.SaveChangesAsync();

            exerciseIds = exercises.Select(exercise => exercise.Id).ToArray();
            muscleId = muscle.Id;
            equipmentId = equipment.Id;
            ownWorkout = own.Workouts.Single().Id;
            ownPlan = own.Id;
            boughtWorkout = copy.Workouts.Single().Id;
            boughtClientPlan = clientPlan.Id;
            otherOwn = otherOwnPlan.Workouts.Single().Id;
            catalogWorkout = catalog.Workouts.Single().Id;
        });

        using var login = await app.LoginAsync("boss", AuthTestHost.NewPassword);
        var adminToken = (await login.ReadJsonAsync()).GetProperty("token").GetString()!;
        return new Session(
            app, client, client2, trainer, adminToken, exerciseIds, muscleId, equipmentId,
            ownWorkout, ownPlan, boughtWorkout, boughtClientPlan, otherOwn, catalogWorkout);
    }

    private static Task<HttpResponseMessage> SendAsync(Session session, HttpMethod method, string path, string? token = null, object? body = null) =>
        session.App.SendAsync(method, path, token ?? session.Client, body);

    private static async Task<int> StartIdAsync(Session session, object? body = null, string? token = null)
    {
        using var response = await SendAsync(session, HttpMethod.Post, ApiRoutes.Workouts, token, body ?? new { name = "Brzi trening" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.ReadJsonAsync()).GetProperty("id").GetInt32();
    }

    private static object SetBody(decimal weight = 60m, int reps = 8, int? rir = 2) =>
        new { setType = nameof(SetType.Normal), weightKg = weight, reps, rir };

    // Adds an exercise and one set to the workout and returns the ids (log exercise id, set id).
    private static async Task<(int ExerciseId, int SetId)> AddExerciseWithSetAsync(Session session, int workoutId, int exerciseId, string? token = null)
    {
        using var added = await SendAsync(session, HttpMethod.Post, $"{ApiRoutes.Workouts}/{workoutId}/exercises", token, new { exerciseId });
        Assert.Equal(HttpStatusCode.OK, added.StatusCode);
        var logExerciseId = (await added.ReadJsonAsync()).GetProperty("exercises").EnumerateArray()
            .Single(item => item.GetProperty("exerciseId").GetInt32() == exerciseId).GetProperty("id").GetInt32();

        using var set = await SendAsync(session, HttpMethod.Post, $"{ApiRoutes.Workouts}/{workoutId}/exercises/{logExerciseId}/sets", token, SetBody());
        Assert.Equal(HttpStatusCode.OK, set.StatusCode);
        var setId = (await set.ReadJsonAsync()).GetProperty("exercises").EnumerateArray()
            .Single(item => item.GetProperty("id").GetInt32() == logExerciseId).GetProperty("sets")[0].GetProperty("id").GetInt32();
        return (logExerciseId, setId);
    }

    private static async Task AddCompletedSetAsync(Session session, int workoutId)
    {
        var ids = await AddExerciseWithSetAsync(session, workoutId, session.ExerciseIds[0]);
        using var done = await SendAsync(session, HttpMethod.Post, $"{ApiRoutes.Workouts}/{workoutId}/exercises/{ids.ExerciseId}/sets/{ids.SetId}/complete");
        Assert.Equal(HttpStatusCode.OK, done.StatusCode);
    }

    private static async Task<string> DetailAsync(HttpResponseMessage response) =>
        (await response.ReadJsonAsync()).GetProperty("detail").GetString()!;

    // ---------- start, single active workout ----------

    [Fact]
    public async Task A_client_starts_an_empty_workout_and_a_second_start_is_refused()
    {
        await using var session = await StartAsync();

        using var started = await SendAsync(session, HttpMethod.Post, ApiRoutes.Workouts, body: new { });
        Assert.Equal(HttpStatusCode.Created, started.StatusCode);
        var json = await started.ReadJsonAsync();
        Assert.Equal(WorkoutMessages.DefaultName, json.GetProperty("name").GetString());
        Assert.Equal("InProgress", json.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, json.GetProperty("clientPlanId").ValueKind);
        Assert.Equal(JsonValueKind.Null, json.GetProperty("planWorkoutId").ValueKind);
        Assert.Equal(0, json.GetProperty("exercises").GetArrayLength());
        Assert.True((DateTime.UtcNow - json.GetProperty("startedAt").GetDateTime().ToUniversalTime()).Duration() < TimeSpan.FromMinutes(1));

        using var second = await SendAsync(session, HttpMethod.Post, ApiRoutes.Workouts, body: new { name = "Drugi" });
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Equal(WorkoutMessages.AlreadyActive, await DetailAsync(second));

        // The refusal is per user: another client starts at the same time.
        await StartIdAsync(session, token: session.Client2);

        await session.App.WithDbAsync(async context =>
            Assert.Equal(2, await context.WorkoutLogs.CountAsync(log => log.Status == WorkoutLogStatus.InProgress)));
    }

    [Fact]
    public async Task Only_clients_log_workouts()
    {
        await using var session = await StartAsync();

        using var trainer = await SendAsync(session, HttpMethod.Post, ApiRoutes.Workouts, session.Trainer, new { });
        Assert.Equal(HttpStatusCode.Forbidden, trainer.StatusCode);
        using var admin = await SendAsync(session, HttpMethod.Get, $"{ApiRoutes.Workouts}/active", session.Admin);
        Assert.Equal(HttpStatusCode.Forbidden, admin.StatusCode);
        using var anonymous = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.Workouts}/active", null);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
    }

    [Fact]
    public async Task The_active_workout_is_returned_until_it_is_discarded_and_then_a_new_one_can_start()
    {
        await using var session = await StartAsync();

        using var none = await SendAsync(session, HttpMethod.Get, $"{ApiRoutes.Workouts}/active");
        Assert.Equal(HttpStatusCode.NoContent, none.StatusCode);

        var id = await StartIdAsync(session);
        using var active = await SendAsync(session, HttpMethod.Get, $"{ApiRoutes.Workouts}/active");
        Assert.Equal(id, (await active.ReadJsonAsync()).GetProperty("id").GetInt32());

        using var otherUser = await SendAsync(session, HttpMethod.Get, $"{ApiRoutes.Workouts}/active", session.Client2);
        Assert.Equal(HttpStatusCode.NoContent, otherUser.StatusCode);

        using var discarded = await SendAsync(session, HttpMethod.Post, $"{ApiRoutes.Workouts}/{id}/discard");
        Assert.Equal(HttpStatusCode.OK, discarded.StatusCode);
        Assert.Equal("Discarded", (await discarded.ReadJsonAsync()).GetProperty("status").GetString());

        using var afterDiscard = await SendAsync(session, HttpMethod.Get, $"{ApiRoutes.Workouts}/active");
        Assert.Equal(HttpStatusCode.NoContent, afterDiscard.StatusCode);
        await StartIdAsync(session);

        // Discard is a status change, never a delete.
        await session.App.WithDbAsync(async context =>
        {
            var log = await context.WorkoutLogs.SingleAsync(item => item.Id == id);
            Assert.Equal(WorkoutLogStatus.Discarded, log.Status);
            Assert.NotNull(log.EndedAt);
        });
    }

    [Fact]
    public async Task Start_validates_the_name()
    {
        await using var session = await StartAsync();

        using var response = await SendAsync(session, HttpMethod.Post, ApiRoutes.Workouts, body: new { name = "A" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(WorkoutMessages.NameLength, (await response.ReadJsonAsync()).GetProperty("errors").GetProperty("name")[0].GetString());
    }

    // ---------- start from a plan ----------

    [Fact]
    public async Task Starting_from_an_own_plan_sets_only_the_plan_workout_and_returns_the_targets()
    {
        await using var session = await StartAsync();

        using var started = await SendAsync(session, HttpMethod.Post, ApiRoutes.Workouts, body: new { planWorkoutId = session.OwnWorkoutId });
        Assert.Equal(HttpStatusCode.Created, started.StatusCode);
        var json = await started.ReadJsonAsync();
        Assert.Equal("Dan A", json.GetProperty("name").GetString());
        Assert.Equal(JsonValueKind.Null, json.GetProperty("clientPlanId").ValueKind);
        Assert.Equal(session.OwnWorkoutId, json.GetProperty("planWorkoutId").GetInt32());

        var exercises = json.GetProperty("exercises");
        Assert.Equal(2, exercises.GetArrayLength());
        Assert.Equal(session.ExerciseIds[0], exercises[0].GetProperty("exerciseId").GetInt32());
        Assert.Equal(session.ExerciseIds[1], exercises[1].GetProperty("exerciseId").GetInt32());
        Assert.Equal(0, exercises[0].GetProperty("sets").GetArrayLength());
        var target = exercises[0].GetProperty("targets")[0];
        Assert.Equal(6, target.GetProperty("targetReps").GetInt32());
        Assert.Equal(8, target.GetProperty("targetRepsMax").GetInt32());
        Assert.Equal(JsonValueKind.Null, exercises[1].GetProperty("targets")[0].GetProperty("targetRepsMax").ValueKind);
    }

    [Fact]
    public async Task Starting_from_a_bought_plan_copy_sets_the_client_plan_and_the_plan_workout()
    {
        await using var session = await StartAsync();

        using var started = await SendAsync(session, HttpMethod.Post, ApiRoutes.Workouts, body: new { planWorkoutId = session.BoughtWorkoutId });
        Assert.Equal(HttpStatusCode.Created, started.StatusCode);
        var json = await started.ReadJsonAsync();
        Assert.Equal(session.BoughtClientPlanId, json.GetProperty("clientPlanId").GetInt32());
        Assert.Equal(session.BoughtWorkoutId, json.GetProperty("planWorkoutId").GetInt32());
        Assert.Equal(2, json.GetProperty("exercises").GetArrayLength());
    }

    [Theory]
    [InlineData(ClientPlanStatus.Cancelled)]
    [InlineData(ClientPlanStatus.Completed)]
    public async Task Starting_from_a_plan_that_is_no_longer_confirmed_is_refused(ClientPlanStatus status)
    {
        await using var session = await StartAsync();
        await session.App.WithDbAsync(async context =>
        {
            (await context.ClientPlans.SingleAsync(item => item.Id == session.BoughtClientPlanId)).Status = status;
            await context.SaveChangesAsync();
        });

        using var response = await SendAsync(session, HttpMethod.Post, ApiRoutes.Workouts, body: new { planWorkoutId = session.BoughtWorkoutId });
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(WorkoutMessages.PlanNotActive, await DetailAsync(response));
        await session.App.WithDbAsync(async context => Assert.Equal(0, await context.WorkoutLogs.CountAsync()));
    }

    [Fact]
    public async Task Foreign_and_unrelated_plan_workouts_do_not_exist_for_the_caller()
    {
        await using var session = await StartAsync();

        // Another client's own plan, the catalog plan of a trainer (only the personal copy can be used), and a missing id.
        foreach (var planWorkoutId in new[] { session.OtherOwnWorkoutId, session.CatalogWorkoutId, 99999 })
        {
            using var response = await SendAsync(session, HttpMethod.Post, ApiRoutes.Workouts, body: new { planWorkoutId });
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }

        // The bought copy belongs to client1 only.
        using var other = await SendAsync(session, HttpMethod.Post, ApiRoutes.Workouts, session.Client2, new { planWorkoutId = session.BoughtWorkoutId });
        Assert.Equal(HttpStatusCode.NotFound, other.StatusCode);

        // A deleted own plan cannot be used either.
        await session.App.WithDbAsync(async context =>
        {
            (await context.Plans.SingleAsync(plan => plan.Id == session.OwnPlanId)).IsDeleted = true;
            await context.SaveChangesAsync();
        });
        using var deleted = await SendAsync(session, HttpMethod.Post, ApiRoutes.Workouts, body: new { planWorkoutId = session.OwnWorkoutId });
        Assert.Equal(HttpStatusCode.NotFound, deleted.StatusCode);

        await session.App.WithDbAsync(async context => Assert.Equal(0, await context.WorkoutLogs.CountAsync()));
    }

    // ---------- exercises and sets ----------

    [Fact]
    public async Task Exercises_and_sets_are_added_changed_completed_and_removed()
    {
        await using var session = await StartAsync();
        var id = await StartIdAsync(session);
        var (exerciseId, setId) = await AddExerciseWithSetAsync(session, id, session.ExerciseIds[0]);
        var basePath = $"{ApiRoutes.Workouts}/{id}/exercises/{exerciseId}/sets";

        using var updated = await SendAsync(session, HttpMethod.Put, $"{basePath}/{setId}", body: new { setType = "WarmUp", weightKg = 42.5m, reps = 12, rir = (int?)null });
        var set = (await updated.ReadJsonAsync()).GetProperty("exercises")[0].GetProperty("sets")[0];
        Assert.Equal("WarmUp", set.GetProperty("setType").GetString());
        Assert.Equal(42.5m, set.GetProperty("weightKg").GetDecimal());
        Assert.Equal(12, set.GetProperty("reps").GetInt32());
        Assert.Equal(JsonValueKind.Null, set.GetProperty("rir").ValueKind);
        Assert.Equal(JsonValueKind.Null, set.GetProperty("completedAt").ValueKind);

        using var done = await SendAsync(session, HttpMethod.Post, $"{basePath}/{setId}/complete");
        var completedAt = (await done.ReadJsonAsync()).GetProperty("exercises")[0].GetProperty("sets")[0].GetProperty("completedAt").GetDateTime();
        using var again = await SendAsync(session, HttpMethod.Post, $"{basePath}/{setId}/complete");
        Assert.Equal(completedAt, (await again.ReadJsonAsync()).GetProperty("exercises")[0].GetProperty("sets")[0].GetProperty("completedAt").GetDateTime());

        using var second = await SendAsync(session, HttpMethod.Post, basePath, body: SetBody(70m, 5, 1));
        Assert.Equal(2, (await second.ReadJsonAsync()).GetProperty("exercises")[0].GetProperty("sets").GetArrayLength());

        using var removed = await SendAsync(session, HttpMethod.Delete, $"{basePath}/{setId}");
        var left = (await removed.ReadJsonAsync()).GetProperty("exercises")[0].GetProperty("sets");
        Assert.Equal(1, left.GetArrayLength());
        Assert.Equal(0, left[0].GetProperty("order").GetInt32());

        using var removedExercise = await SendAsync(session, HttpMethod.Delete, $"{ApiRoutes.Workouts}/{id}/exercises/{exerciseId}");
        Assert.Equal(0, (await removedExercise.ReadJsonAsync()).GetProperty("exercises").GetArrayLength());
        await session.App.WithDbAsync(async context => Assert.Equal(0, await context.WorkoutSets.CountAsync()));
    }

    [Fact]
    public async Task Set_input_is_validated_with_a_message_per_field()
    {
        await using var session = await StartAsync();
        var id = await StartIdAsync(session);
        var (exerciseId, _) = await AddExerciseWithSetAsync(session, id, session.ExerciseIds[0]);

        using var response = await SendAsync(
            session,
            HttpMethod.Post,
            $"{ApiRoutes.Workouts}/{id}/exercises/{exerciseId}/sets",
            body: new { setType = "Normal", weightKg = 1001m, reps = 0, rir = 11 });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await response.ReadJsonAsync()).GetProperty("errors");
        Assert.Equal(WorkoutMessages.Weight, errors.GetProperty("weightKg")[0].GetString());
        Assert.Equal(WorkoutMessages.Reps, errors.GetProperty("reps")[0].GetString());
        Assert.Equal(WorkoutMessages.Rir, errors.GetProperty("rir")[0].GetString());
    }

    [Fact]
    public async Task The_limits_of_exercises_sets_and_duplicates_are_enforced()
    {
        await using var session = await StartAsync();
        var id = await StartIdAsync(session);
        var (exerciseId, _) = await AddExerciseWithSetAsync(session, id, session.ExerciseIds[0]);

        using var duplicate = await SendAsync(session, HttpMethod.Post, $"{ApiRoutes.Workouts}/{id}/exercises", body: new { exerciseId = session.ExerciseIds[0] });
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal(WorkoutMessages.ExerciseAlreadyAdded, await DetailAsync(duplicate));

        using var missing = await SendAsync(session, HttpMethod.Post, $"{ApiRoutes.Workouts}/{id}/exercises", body: new { exerciseId = 99999 });
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);

        for (var count = 1; count < WorkoutLimits.MaxSetsPerExercise; count++)
        {
            using var ok = await SendAsync(session, HttpMethod.Post, $"{ApiRoutes.Workouts}/{id}/exercises/{exerciseId}/sets", body: SetBody());
            Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        }

        using var tooMany = await SendAsync(session, HttpMethod.Post, $"{ApiRoutes.Workouts}/{id}/exercises/{exerciseId}/sets", body: SetBody());
        Assert.Equal(HttpStatusCode.BadRequest, tooMany.StatusCode);
        Assert.Contains("najviše 20", await DetailAsync(tooMany));
    }

    [Fact]
    public async Task Reordering_changes_only_the_order_of_the_log_and_never_the_plan()
    {
        await using var session = await StartAsync();
        var id = await StartIdAsync(session, new { planWorkoutId = session.OwnWorkoutId });

        async Task<string> PlanSnapshotAsync()
        {
            var snapshot = string.Empty;
            await session.App.WithDbAsync(async context =>
            {
                var items = await context.PlanExercises.AsNoTracking().OrderBy(item => item.Id)
                    .Select(item => $"{item.Id}:{item.PlanWorkoutId}:{item.ExerciseId}:{item.Order}").ToListAsync();
                var sets = await context.PlanExerciseSets.AsNoTracking().OrderBy(item => item.Id)
                    .Select(item => $"{item.Id}:{item.Order}:{item.TargetReps}").ToListAsync();
                snapshot = string.Join('|', items.Concat(sets));
            });
            return snapshot;
        }

        var before = await PlanSnapshotAsync();
        using var active = await SendAsync(session, HttpMethod.Get, $"{ApiRoutes.Workouts}/active");
        var ids = (await active.ReadJsonAsync()).GetProperty("exercises").EnumerateArray().Select(item => item.GetProperty("id").GetInt32()).ToList();
        Assert.Equal(2, ids.Count);

        using var reordered = await SendAsync(session, HttpMethod.Put, $"{ApiRoutes.Workouts}/{id}/exercises/order", body: new { exerciseIds = new[] { ids[1], ids[0] } });
        Assert.Equal(HttpStatusCode.OK, reordered.StatusCode);
        var after = (await reordered.ReadJsonAsync()).GetProperty("exercises");
        Assert.Equal(ids[1], after[0].GetProperty("id").GetInt32());
        Assert.Equal(ids[0], after[1].GetProperty("id").GetInt32());
        // The targets follow their exercise.
        Assert.Equal(session.ExerciseIds[1], after[0].GetProperty("exerciseId").GetInt32());
        Assert.Equal(10, after[0].GetProperty("targets")[0].GetProperty("targetReps").GetInt32());

        Assert.Equal(before, await PlanSnapshotAsync());

        using var incomplete = await SendAsync(session, HttpMethod.Put, $"{ApiRoutes.Workouts}/{id}/exercises/order", body: new { exerciseIds = new[] { ids[0] } });
        Assert.Equal(HttpStatusCode.BadRequest, incomplete.StatusCode);
        using var foreign = await SendAsync(session, HttpMethod.Put, $"{ApiRoutes.Workouts}/{id}/exercises/order", body: new { exerciseIds = new[] { ids[0], 99999 } });
        Assert.Equal(HttpStatusCode.BadRequest, foreign.StatusCode);
    }

    // ---------- unticking a completed set ----------

    private static async Task<JsonElement> FirstSetAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.ReadJsonAsync()).GetProperty("exercises")[0].GetProperty("sets")[0];
    }

    [Fact]
    public async Task Unticking_keeps_the_values_and_ticking_again_gives_a_new_time()
    {
        await using var session = await StartAsync();
        var id = await StartIdAsync(session);
        var (exerciseId, setId) = await AddExerciseWithSetAsync(session, id, session.ExerciseIds[0]);
        var path = $"{ApiRoutes.Workouts}/{id}/exercises/{exerciseId}/sets/{setId}/complete";
        using var done = await SendAsync(session, HttpMethod.Post, path);
        Assert.Equal(HttpStatusCode.OK, done.StatusCode);
        var earlier = DateTime.UtcNow.AddHours(-1);
        await session.App.WithDbAsync(async context =>
        {
            (await context.WorkoutSets.SingleAsync()).CompletedAt = earlier;
            await context.SaveChangesAsync();
        });

        foreach (var _ in new[] { 1, 2 })
        {
            using var unticked = await SendAsync(session, HttpMethod.Delete, path);
            var set = await FirstSetAsync(unticked);
            Assert.Equal(JsonValueKind.Null, set.GetProperty("completedAt").ValueKind);
            Assert.Equal(60m, set.GetProperty("weightKg").GetDecimal());
            Assert.Equal(8, set.GetProperty("reps").GetInt32());
            Assert.Equal(2, set.GetProperty("rir").GetInt32());
        }

        using var ticked = await SendAsync(session, HttpMethod.Post, path);
        var again = (await FirstSetAsync(ticked)).GetProperty("completedAt").GetDateTime().ToUniversalTime();
        Assert.True(again > earlier.AddMinutes(30));
    }

    [Fact]
    public async Task An_unticked_set_does_not_count_after_the_workout_is_finished()
    {
        await using var session = await StartAsync();
        var id = await StartIdAsync(session);
        var (exerciseId, setId) = await AddExerciseWithSetAsync(session, id, session.ExerciseIds[0]);
        var sets = $"{ApiRoutes.Workouts}/{id}/exercises/{exerciseId}/sets";
        using var first = await SendAsync(session, HttpMethod.Post, $"{sets}/{setId}/complete");
        using var added = await SendAsync(session, HttpMethod.Post, sets, body: SetBody(100m, 10));
        var heavyId = (await added.ReadJsonAsync()).GetProperty("exercises")[0].GetProperty("sets")[1].GetProperty("id").GetInt32();
        using var second = await SendAsync(session, HttpMethod.Post, $"{sets}/{heavyId}/complete");
        using var unticked = await SendAsync(session, HttpMethod.Delete, $"{sets}/{heavyId}/complete");
        Assert.Equal(HttpStatusCode.OK, unticked.StatusCode);
        using var finished = await SendAsync(session, HttpMethod.Post, $"{ApiRoutes.Workouts}/{id}/finish", body: new { });
        Assert.Equal(HttpStatusCode.OK, finished.StatusCode);

        using var details = await SendAsync(session, HttpMethod.Get, $"{ApiRoutes.Workouts}/{id}");
        var json = await details.ReadJsonAsync();
        Assert.Equal(480m, json.GetProperty("volumeKg").GetDecimal());
        Assert.Equal(2, json.GetProperty("exercises")[0].GetProperty("sets").GetArrayLength());

        using var history = await SendAsync(session, HttpMethod.Get, $"{ApiRoutes.Workouts}/history");
        var item = (await history.ReadJsonAsync()).GetProperty("items")[0];
        Assert.Equal(1, item.GetProperty("completedSetCount").GetInt32());
        Assert.Equal(480m, item.GetProperty("volumeKg").GetDecimal());

        using var records = await SendAsync(session, HttpMethod.Get, $"{ApiRoutes.Progress}/records");
        var record = (await records.ReadJsonAsync()).GetProperty("items")[0];
        Assert.Equal(60m, record.GetProperty("maxWeightKg").GetDecimal());
        Assert.Equal(480m, record.GetProperty("bestSetVolumeKg").GetDecimal());

        using var volume = await SendAsync(session, HttpMethod.Get, $"{ApiRoutes.Progress}/volume");
        var total = (await volume.ReadJsonAsync()).GetProperty("weeks").EnumerateArray()
            .SelectMany(week => week.GetProperty("muscleGroups").EnumerateArray())
            .Sum(group => group.GetProperty("volumeKg").GetDecimal());
        Assert.Equal(480m, total);

        var next = await StartIdAsync(session);
        using var again = await SendAsync(session, HttpMethod.Post, $"{ApiRoutes.Workouts}/{next}/exercises", body: new { exerciseId = session.ExerciseIds[0] });
        var previous = (await again.ReadJsonAsync()).GetProperty("exercises")[0].GetProperty("previous").GetProperty("sets");
        Assert.Equal(1, previous.GetArrayLength());
        Assert.Equal(60m, previous[0].GetProperty("weightKg").GetDecimal());
    }

    [Fact]
    public async Task Unticking_the_only_completed_set_refuses_the_finish_and_brings_back_the_forgotten_flag()
    {
        await using var session = await StartAsync();
        var id = await StartIdAsync(session);
        await AddCompletedSetAsync(session, id);
        await session.App.WithDbAsync(async context =>
        {
            (await context.WorkoutLogs.SingleAsync()).StartedAt = DateTime.UtcNow.AddDays(-1);
            await context.SaveChangesAsync();
        });
        using var active = await SendAsync(session, HttpMethod.Get, $"{ApiRoutes.Workouts}/active");
        var json = await active.ReadJsonAsync();
        Assert.False(json.GetProperty("isForgotten").GetBoolean());
        var exercise = json.GetProperty("exercises")[0];
        var path = $"{ApiRoutes.Workouts}/{id}/exercises/{exercise.GetProperty("id").GetInt32()}/sets/{exercise.GetProperty("sets")[0].GetProperty("id").GetInt32()}/complete";

        using var unticked = await SendAsync(session, HttpMethod.Delete, path);
        Assert.True((await unticked.ReadJsonAsync()).GetProperty("isForgotten").GetBoolean());

        using var finish = await SendAsync(session, HttpMethod.Post, $"{ApiRoutes.Workouts}/{id}/finish", body: new { });
        Assert.Equal(HttpStatusCode.BadRequest, finish.StatusCode);
        Assert.Equal(WorkoutMessages.NoCompletedSet, await DetailAsync(finish));
    }

    [Theory]
    [InlineData("finish")]
    [InlineData("discard")]
    public async Task A_set_cannot_be_unticked_after_the_workout_is_over(string ending)
    {
        await using var session = await StartAsync();
        var id = await StartIdAsync(session);
        var (exerciseId, setId) = await AddExerciseWithSetAsync(session, id, session.ExerciseIds[0]);
        var path = $"{ApiRoutes.Workouts}/{id}/exercises/{exerciseId}/sets/{setId}/complete";
        using var done = await SendAsync(session, HttpMethod.Post, path);
        using var ended = await SendAsync(session, HttpMethod.Post, $"{ApiRoutes.Workouts}/{id}/{ending}", body: new { });
        Assert.Equal(HttpStatusCode.OK, ended.StatusCode);

        using var response = await SendAsync(session, HttpMethod.Delete, path);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(WorkoutMessages.NotInProgress, await DetailAsync(response));
        await session.App.WithDbAsync(async context => Assert.NotNull((await context.WorkoutSets.SingleAsync()).CompletedAt));
    }

    // ---------- ownership ----------

    [Fact]
    public async Task A_workout_of_another_user_does_not_exist_for_the_caller()
    {
        await using var session = await StartAsync();
        var id = await StartIdAsync(session);
        var (exerciseId, setId) = await AddExerciseWithSetAsync(session, id, session.ExerciseIds[0]);
        var path = $"{ApiRoutes.Workouts}/{id}";

        var calls = new (HttpMethod Method, string Path, object? Body)[]
        {
            (HttpMethod.Post, $"{path}/exercises", new { exerciseId = session.ExerciseIds[1] }),
            (HttpMethod.Delete, $"{path}/exercises/{exerciseId}", null),
            (HttpMethod.Put, $"{path}/exercises/order", new { exerciseIds = new[] { exerciseId } }),
            (HttpMethod.Post, $"{path}/exercises/{exerciseId}/sets", SetBody()),
            (HttpMethod.Put, $"{path}/exercises/{exerciseId}/sets/{setId}", SetBody()),
            (HttpMethod.Delete, $"{path}/exercises/{exerciseId}/sets/{setId}", null),
            (HttpMethod.Post, $"{path}/exercises/{exerciseId}/sets/{setId}/complete", null),
            (HttpMethod.Delete, $"{path}/exercises/{exerciseId}/sets/{setId}/complete", null),
            (HttpMethod.Post, $"{path}/finish", new { }),
            (HttpMethod.Post, $"{path}/discard", null),
        };

        foreach (var call in calls)
        {
            using var response = await SendAsync(session, call.Method, call.Path, session.Client2, call.Body);
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }

        // Nothing changed.
        await session.App.WithDbAsync(async context =>
        {
            Assert.Equal(WorkoutLogStatus.InProgress, (await context.WorkoutLogs.SingleAsync()).Status);
            Assert.Equal(1, await context.WorkoutLogExercises.CountAsync());
            Assert.Equal(1, await context.WorkoutSets.CountAsync());
            Assert.Equal(0, await context.WorkoutLogStatusChanges.CountAsync());
        });
    }

    [Fact]
    public async Task A_set_of_another_exercise_of_the_same_workout_is_not_found()
    {
        await using var session = await StartAsync();
        var id = await StartIdAsync(session);
        var (_, setId) = await AddExerciseWithSetAsync(session, id, session.ExerciseIds[0]);
        var (otherExerciseId, _) = await AddExerciseWithSetAsync(session, id, session.ExerciseIds[1]);

        using var response = await SendAsync(session, HttpMethod.Post, $"{ApiRoutes.Workouts}/{id}/exercises/{otherExerciseId}/sets/{setId}/complete");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // ---------- finish and discard ----------

    [Fact]
    public async Task Finishing_needs_a_completed_set_and_writes_one_audit_row()
    {
        await using var session = await StartAsync();
        var id = await StartIdAsync(session);

        using var empty = await SendAsync(session, HttpMethod.Post, $"{ApiRoutes.Workouts}/{id}/finish", body: new { });
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        Assert.Equal(WorkoutMessages.NoCompletedSet, await DetailAsync(empty));

        var (exerciseId, setId) = await AddExerciseWithSetAsync(session, id, session.ExerciseIds[0]);
        using var notCompleted = await SendAsync(session, HttpMethod.Post, $"{ApiRoutes.Workouts}/{id}/finish", body: new { });
        Assert.Equal(HttpStatusCode.BadRequest, notCompleted.StatusCode);

        using var done = await SendAsync(session, HttpMethod.Post, $"{ApiRoutes.Workouts}/{id}/exercises/{exerciseId}/sets/{setId}/complete");
        Assert.Equal(HttpStatusCode.OK, done.StatusCode);
        await session.App.WithDbAsync(async context => Assert.Equal(0, await context.WorkoutLogStatusChanges.CountAsync()));

        using var finished = await SendAsync(session, HttpMethod.Post, $"{ApiRoutes.Workouts}/{id}/finish", body: new { });
        Assert.Equal(HttpStatusCode.OK, finished.StatusCode);
        var json = await finished.ReadJsonAsync();
        Assert.Equal("Completed", json.GetProperty("status").GetString());
        Assert.NotEqual(JsonValueKind.Null, json.GetProperty("endedAt").ValueKind);

        var userId = await session.App.UserIdAsync("client1");
        await session.App.WithDbAsync(async context =>
        {
            var change = await context.WorkoutLogStatusChanges.SingleAsync();
            Assert.Equal(id, change.WorkoutLogId);
            Assert.Equal(WorkoutLogStatus.InProgress, change.FromStatus);
            Assert.Equal(WorkoutLogStatus.Completed, change.ToStatus);
            Assert.Equal(userId, change.ChangedById);
            Assert.True((DateTime.UtcNow - change.ChangedAt).Duration() < TimeSpan.FromMinutes(1));
        });

        // A finished workout is final: no change, no second finish, no discard, and still one audit row.
        using var again = await SendAsync(session, HttpMethod.Post, $"{ApiRoutes.Workouts}/{id}/finish", body: new { });
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        using var discard = await SendAsync(session, HttpMethod.Post, $"{ApiRoutes.Workouts}/{id}/discard");
        Assert.Equal(HttpStatusCode.Conflict, discard.StatusCode);
        using var addSet = await SendAsync(session, HttpMethod.Post, $"{ApiRoutes.Workouts}/{id}/exercises/{exerciseId}/sets", body: SetBody());
        Assert.Equal(HttpStatusCode.Conflict, addSet.StatusCode);
        Assert.Equal(WorkoutMessages.NotInProgress, await DetailAsync(addSet));
        await session.App.WithDbAsync(async context => Assert.Equal(1, await context.WorkoutLogStatusChanges.CountAsync()));
    }

    [Fact]
    public async Task An_invalid_end_time_is_refused_with_a_message_under_the_field()
    {
        await using var session = await StartAsync();
        var id = await StartIdAsync(session);
        await AddCompletedSetAsync(session, id);
        var path = $"{ApiRoutes.Workouts}/{id}/finish";

        async Task<string> ErrorForAsync(DateTime endedAt)
        {
            using var response = await SendAsync(session, HttpMethod.Post, path, body: new { endMode = "Custom", endedAt });
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            return (await response.ReadJsonAsync()).GetProperty("errors").GetProperty("endedAt")[0].GetString()!;
        }

        Assert.Equal(WorkoutMessages.EndedAtNotAfterStart, await ErrorForAsync(DateTime.UtcNow.AddHours(-3)));
        Assert.Equal(WorkoutMessages.EndedAtInFuture, await ErrorForAsync(DateTime.UtcNow.AddMinutes(10)));

        await session.App.WithDbAsync(async context =>
        {
            Assert.Equal(WorkoutLogStatus.InProgress, (await context.WorkoutLogs.SingleAsync()).Status);
            Assert.Equal(0, await context.WorkoutLogStatusChanges.CountAsync());
        });

        // An end time a minute ahead is inside the clock skew.
        using var accepted = await SendAsync(session, HttpMethod.Post, path, body: new { endMode = "Custom", endedAt = DateTime.UtcNow.AddMinutes(1) });
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
    }

    [Fact]
    public async Task Discard_writes_one_audit_row_and_keeps_the_workout()
    {
        await using var session = await StartAsync();
        var id = await StartIdAsync(session);

        using var response = await SendAsync(session, HttpMethod.Post, $"{ApiRoutes.Workouts}/{id}/discard");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        await session.App.WithDbAsync(async context =>
        {
            var change = await context.WorkoutLogStatusChanges.SingleAsync();
            Assert.Equal(WorkoutLogStatus.InProgress, change.FromStatus);
            Assert.Equal(WorkoutLogStatus.Discarded, change.ToStatus);
            Assert.Equal(1, await context.WorkoutLogs.CountAsync());
        });
    }

    // ---------- state machine ----------

    private static readonly DateTime Now = new(2026, 12, 21, 12, 0, 0, DateTimeKind.Utc);

    private static (WorkoutStateMachine Machine, FitTrackDbContext Context) NewMachine()
    {
        var options = new DbContextOptionsBuilder<FitTrackDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        var context = new FitTrackDbContext(options);
        return (new WorkoutStateMachine(context), context);
    }

    private static WorkoutLog InProgress(int userId = 7) => new()
    {
        Id = 1,
        UserId = userId,
        Name = "Trening",
        Status = WorkoutLogStatus.InProgress,
        StartedAt = Now.AddHours(-1),
    };

    private static string FieldMessage(BusinessException exception) => exception.Errors![WorkoutMessages.EndedAtField][0];

    [Fact]
    public void The_end_time_may_be_up_to_two_minutes_ahead_and_not_a_second_more()
    {
        var (machine, context) = NewMachine();
        using var _ = context;

        var accepted = InProgress();
        machine.Apply(accepted, WorkoutLogStatus.Completed, 7, Now, Now.AddMinutes(2), null);
        Assert.Equal(Now.AddMinutes(2), accepted.EndedAt);

        var refused = InProgress();
        var exception = Assert.Throws<BusinessException>(() =>
            machine.Apply(refused, WorkoutLogStatus.Completed, 7, Now, Now.AddMinutes(2).AddSeconds(1), null));
        Assert.Equal(WorkoutMessages.EndedAtInFuture, FieldMessage(exception));
        Assert.Equal(WorkoutLogStatus.InProgress, refused.Status);
        Assert.Null(refused.EndedAt);
    }

    [Fact]
    public void The_end_time_must_be_after_the_start()
    {
        var (machine, context) = NewMachine();
        using var _ = context;
        var log = InProgress();

        var atStart = Assert.Throws<BusinessException>(() => machine.Apply(log, WorkoutLogStatus.Completed, 7, Now, log.StartedAt, null));
        Assert.Equal(WorkoutMessages.EndedAtNotAfterStart, FieldMessage(atStart));
        var before = Assert.Throws<BusinessException>(() => machine.Apply(log, WorkoutLogStatus.Completed, 7, Now, log.StartedAt.AddSeconds(-1), null));
        Assert.Equal(WorkoutMessages.EndedAtNotAfterStart, FieldMessage(before));

        machine.Apply(log, WorkoutLogStatus.Completed, 7, Now, log.StartedAt.AddSeconds(1), null);
        Assert.Equal(log.StartedAt.AddSeconds(1), log.EndedAt);
    }

    [Fact]
    public void The_end_time_must_not_be_before_the_last_completed_set()
    {
        var (machine, context) = NewMachine();
        using var _ = context;
        var lastSet = Now.AddMinutes(-10);

        var before = InProgress();
        var exception = Assert.Throws<BusinessException>(() =>
            machine.Apply(before, WorkoutLogStatus.Completed, 7, Now, lastSet.AddSeconds(-1), lastSet));
        Assert.Equal(WorkoutMessages.EndedAtBeforeLastSet, FieldMessage(exception));

        var equal = InProgress();
        machine.Apply(equal, WorkoutLogStatus.Completed, 7, Now, lastSet, lastSet);
        Assert.Equal(lastSet, equal.EndedAt);
    }

    [Fact]
    public void Without_an_end_time_the_server_time_is_used()
    {
        var (machine, context) = NewMachine();
        using var _ = context;
        var log = InProgress();

        machine.Apply(log, WorkoutLogStatus.Completed, 7, Now, null, Now.AddMinutes(-5));

        Assert.Equal(Now, log.EndedAt);
        Assert.Equal(WorkoutLogStatus.Completed, log.Status);
    }

    [Fact]
    public void Every_transition_adds_one_audit_row_and_a_refused_one_adds_none()
    {
        var (machine, context) = NewMachine();
        using var _ = context;

        var finished = InProgress();
        machine.Apply(finished, WorkoutLogStatus.Completed, 7, Now, null, null);
        var discarded = InProgress();
        discarded.Id = 2;
        machine.Apply(discarded, WorkoutLogStatus.Discarded, 7, Now, null, null);
        Assert.Equal(2, context.ChangeTracker.Entries<WorkoutLogStatusChange>().Count());

        // Refused: wrong owner, a final status, and a target that is not in the table.
        Assert.Throws<ForbiddenException>(() => machine.Apply(InProgress(), WorkoutLogStatus.Completed, 8, Now, null, null));
        Assert.Throws<ConflictException>(() => machine.Apply(finished, WorkoutLogStatus.Discarded, 7, Now, null, null));
        Assert.Throws<ConflictException>(() => machine.Apply(discarded, WorkoutLogStatus.Completed, 7, Now, null, null));
        Assert.Throws<ConflictException>(() => machine.Apply(InProgress(), WorkoutLogStatus.InProgress, 7, Now, null, null));
        Assert.Equal(2, context.ChangeTracker.Entries<WorkoutLogStatusChange>().Count());

        var rows = context.ChangeTracker.Entries<WorkoutLogStatusChange>().Select(entry => entry.Entity).ToList();
        Assert.Contains(rows, row => row.ToStatus == WorkoutLogStatus.Completed && row.ChangedById == 7 && row.ChangedAt == Now);
        Assert.Contains(rows, row => row.ToStatus == WorkoutLogStatus.Discarded && row.FromStatus == WorkoutLogStatus.InProgress);
    }

    // ---------- custom exercises ----------

    private static object ExerciseBody(Session session, string name = "Moj bicepsni pregib") =>
        new { name, muscleGroupId = session.MuscleGroupId, equipmentTypeId = session.EquipmentTypeId, description = "Vlastita vježba." };

    private static async Task<int> CreateCustomAsync(Session session, string token, string name = "Moj bicepsni pregib")
    {
        using var response = await session.App.SendAsync(HttpMethod.Post, $"{ApiRoutes.Exercises}/custom", token, ExerciseBody(session, name));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.ReadJsonAsync()).GetProperty("id").GetInt32();
    }

    [Fact]
    public async Task Only_clients_create_custom_exercises()
    {
        await using var session = await StartAsync();

        using var created = await session.App.SendAsync(HttpMethod.Post, $"{ApiRoutes.Exercises}/custom", session.Client, ExerciseBody(session));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var json = await created.ReadJsonAsync();
        Assert.True(json.GetProperty("isCustom").GetBoolean());
        Assert.True(json.GetProperty("canEdit").GetBoolean());

        var userId = await session.App.UserIdAsync("client1");
        await session.App.WithDbAsync(async context =>
            Assert.Equal(userId, (await context.Exercises.SingleAsync(item => item.IsCustom)).CreatedById));

        foreach (var token in new[] { session.Trainer, session.Admin })
        {
            using var refused = await session.App.SendAsync(HttpMethod.Post, $"{ApiRoutes.Exercises}/custom", token, ExerciseBody(session, "Druga"));
            Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
        }

        using var anonymous = await session.App.SendAsync(HttpMethod.Post, $"{ApiRoutes.Exercises}/custom", null, ExerciseBody(session));
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
    }

    [Fact]
    public async Task A_custom_exercise_is_invisible_to_other_users_in_lists_and_details()
    {
        await using var session = await StartAsync();
        var id = await CreateCustomAsync(session, session.Client, "Tajna vježba");

        async Task<bool> InListAsync(string token)
        {
            using var response = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.Exercises}?search=Tajna&pageSize=100", token);
            return (await response.ReadJsonAsync()).GetProperty("items").GetArrayLength() == 1;
        }

        Assert.True(await InListAsync(session.Client));
        foreach (var token in new[] { session.Client2, session.Trainer, session.Admin })
        {
            Assert.False(await InListAsync(token));
            using var details = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.Exercises}/{id}", token);
            Assert.Equal(HttpStatusCode.NotFound, details.StatusCode);
        }

        // It cannot be added to another client's workout either.
        var workoutId = await StartIdAsync(session, token: session.Client2);
        using var added = await session.App.SendAsync(HttpMethod.Post, $"{ApiRoutes.Workouts}/{workoutId}/exercises", session.Client2, new { exerciseId = id });
        Assert.Equal(HttpStatusCode.BadRequest, added.StatusCode);
    }

    [Fact]
    public async Task Custom_names_are_unique_per_creator_and_never_reveal_another_users_exercise()
    {
        await using var session = await StartAsync();
        await CreateCustomAsync(session, session.Client);

        // The same creator cannot repeat the name, ignoring letter case, and is told about their own exercise only.
        using var duplicate = await session.App.SendAsync(HttpMethod.Post, $"{ApiRoutes.Exercises}/custom", session.Client, ExerciseBody(session, "  MOJ BICEPSNI PREGIB "));
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal(ExerciseMessages.DuplicateCustomName, (await duplicate.ReadJsonAsync()).GetProperty("errors").GetProperty("name")[0].GetString());

        // Another client may use the same name and gets no hint that it exists elsewhere.
        var second = await CreateCustomAsync(session, session.Client2);

        // Renaming to an own existing name is refused, renaming to its own name is not.
        var third = await CreateCustomAsync(session, session.Client2, "Drugi naziv");
        using var clash = await session.App.SendAsync(HttpMethod.Put, $"{ApiRoutes.Exercises}/{third}", session.Client2, ExerciseBody(session));
        Assert.Equal(HttpStatusCode.Conflict, clash.StatusCode);
        using var same = await session.App.SendAsync(HttpMethod.Put, $"{ApiRoutes.Exercises}/{second}", session.Client2, ExerciseBody(session));
        Assert.Equal(HttpStatusCode.OK, same.StatusCode);

        // A deleted custom exercise gives its name back.
        using var deleted = await session.App.SendAsync(HttpMethod.Delete, $"{ApiRoutes.Exercises}/{second}", session.Client2);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        await CreateCustomAsync(session, session.Client2);
    }

    [Fact]
    public async Task A_custom_exercise_in_a_workout_or_a_plan_cannot_be_deleted()
    {
        await using var session = await StartAsync();
        var inWorkout = await CreateCustomAsync(session, session.Client, "U treningu");
        var inPlan = await CreateCustomAsync(session, session.Client, "U planu");
        var unused = await CreateCustomAsync(session, session.Client, "Nekorištena");

        var workoutId = await StartIdAsync(session);
        using var added = await session.App.SendAsync(HttpMethod.Post, $"{ApiRoutes.Workouts}/{workoutId}/exercises", session.Client, new { exerciseId = inWorkout });
        Assert.Equal(HttpStatusCode.OK, added.StatusCode);

        using var blocked = await session.App.SendAsync(HttpMethod.Delete, $"{ApiRoutes.Exercises}/{inWorkout}", session.Client);
        Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);
        Assert.Contains("(broj treninga: 1)", await DetailAsync(blocked));

        await session.App.WithDbAsync(async context =>
        {
            var workout = await context.PlanWorkouts.SingleAsync(item => item.PlanId == session.OwnPlanId);
            context.PlanExercises.Add(new PlanExercise { PlanWorkoutId = workout.Id, ExerciseId = inPlan, Order = 5 });
            await context.SaveChangesAsync();
        });
        using var blockedByPlan = await session.App.SendAsync(HttpMethod.Delete, $"{ApiRoutes.Exercises}/{inPlan}", session.Client);
        Assert.Equal(HttpStatusCode.Conflict, blockedByPlan.StatusCode);
        Assert.Contains("(broj planova: 1)", await DetailAsync(blockedByPlan));

        using var free = await session.App.SendAsync(HttpMethod.Delete, $"{ApiRoutes.Exercises}/{unused}", session.Client);
        Assert.Equal(HttpStatusCode.NoContent, free.StatusCode);

        // Another user cannot delete it at all.
        using var foreign = await session.App.SendAsync(HttpMethod.Delete, $"{ApiRoutes.Exercises}/{inWorkout}", session.Client2);
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);

        // Once the workout is discarded it no longer counts.
        using var discarded = await SendAsync(session, HttpMethod.Post, $"{ApiRoutes.Workouts}/{workoutId}/discard");
        Assert.Equal(HttpStatusCode.OK, discarded.StatusCode);
        using var afterDiscard = await session.App.SendAsync(HttpMethod.Delete, $"{ApiRoutes.Exercises}/{inWorkout}", session.Client);
        Assert.Equal(HttpStatusCode.NoContent, afterDiscard.StatusCode);
    }
}
