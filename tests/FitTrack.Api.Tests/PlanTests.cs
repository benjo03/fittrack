using System.Net;
using System.Text.Json;
using FitTrack.Api.Constants;
using FitTrack.Api.Data.Seeding;
using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;
using Microsoft.EntityFrameworkCore;

namespace FitTrack.Api.Tests;

public sealed class PlanTests
{
    private sealed record Session(
        TestApp App,
        string Admin,
        string Client,
        string Trainer,
        string Trainer2,
        string Pending,
        int ClientId,
        int TrainerId,
        int SplitTypeId,
        int[] ExerciseIds,
        int HiddenExerciseId) : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => App.DisposeAsync();
    }

    private static async Task<Session> StartAsync()
    {
        var app = await TestApp.StartAsync();
        await app.WithDbAsync(context => RoleSeeder.SeedAsync(context, CancellationToken.None));

        var client = await app.RegisterAsync("client1");
        var trainer = await app.RegisterAsync("trainer1", "trainer");
        var trainer2 = await app.RegisterAsync("trainer2", "trainer");
        var pending = await app.RegisterAsync("trainer3", "trainer");
        await app.RegisterAsync("boss");

        var splitTypeId = 0;
        var exerciseIds = new int[3];
        var hiddenId = 0;
        await app.WithDbAsync(async context =>
        {
            var admin = await context.Roles.SingleAsync(role => role.Name == AppRoles.Admin);
            (await context.Users.SingleAsync(user => user.Username == "boss")).RoleId = admin.Id;

            foreach (var username in new[] { "trainer1", "trainer2" })
            {
                var id = (await context.Users.SingleAsync(user => user.Username == username)).Id;
                (await context.TrainerVerifications.SingleAsync(item => item.TrainerId == id)).Status = TrainerVerificationStatus.Verified;
            }

            var split = new SplitType { Name = "Push / Pull / Legs" };
            var muscle = new MuscleGroup { Name = "Grudi" };
            var equipment = new EquipmentType { Name = "Šipka" };
            context.AddRange(split, muscle, equipment);
            await context.SaveChangesAsync();

            var exercises = new[] { "Potisak", "Zgib", "Čučanj" }
                .Select(name => new Exercise { Name = name, MuscleGroupId = muscle.Id, EquipmentTypeId = equipment.Id })
                .ToList();
            var hidden = new Exercise
            {
                Name = "Tuđa vježba",
                MuscleGroupId = muscle.Id,
                EquipmentTypeId = equipment.Id,
                IsCustom = true,
                CreatedById = (await context.Users.SingleAsync(user => user.Username == "trainer2")).Id,
            };
            context.Exercises.AddRange(exercises);
            context.Exercises.Add(hidden);
            await context.SaveChangesAsync();

            splitTypeId = split.Id;
            exerciseIds = exercises.Select(exercise => exercise.Id).ToArray();
            hiddenId = hidden.Id;
        });

        using var login = await app.LoginAsync("boss", AuthTestHost.NewPassword);
        var adminToken = (await login.ReadJsonAsync()).GetProperty("token").GetString()!;

        return new Session(
            app, adminToken, client, trainer, trainer2, pending,
            await app.UserIdAsync("client1"), await app.UserIdAsync("trainer1"), splitTypeId, exerciseIds, hiddenId);
    }

    private static object Set(int reps = 8, int? rir = 2, SetType type = SetType.Normal, bool unilateral = false, int? id = null, int? repsMax = null) =>
        new { id, setType = type.ToString(), targetReps = reps, targetRepsMax = repsMax, targetRir = rir, isUnilateral = unilateral };

    private static object Item(int exerciseId, int? id = null, params object[] sets) =>
        new { id, exerciseId, sets = sets.Length == 0 ? new[] { Set() } : sets };

    private static object Workout(string name, int? id = null, params object[] exercises) =>
        new { id, name, exercises };

    private static object Plan(Session session, string name = "Moj plan", decimal price = 29.90m, int weeks = 8, params object[] workouts) => new
    {
        name,
        description = "Opis",
        splitTypeId = session.SplitTypeId,
        durationWeeks = weeks,
        price,
        workouts = workouts.Length == 0
            ? new[]
            {
                Workout("Push", null, Item(session.ExerciseIds[0], null, Set(10, 2, SetType.WarmUp), Set(8), Set(8)), Item(session.ExerciseIds[1])),
                Workout("Pull", null, Item(session.ExerciseIds[2])),
            }
            : workouts,
    };

    private static async Task<int> CreateAsync(Session session, string? token = null, object? body = null, string name = "Moj plan")
    {
        using var response = await session.App.SendAsync(HttpMethod.Post, ApiRoutes.Plans, token ?? session.Trainer, body ?? Plan(session, name));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.ReadJsonAsync()).GetProperty("id").GetInt32();
    }

    private static async Task PublishAsync(Session session, int id, string? token = null)
    {
        using var response = await session.App.SendAsync(HttpMethod.Post, $"{ApiRoutes.Plans}/{id}/publish", token ?? session.Trainer);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static string FieldError(JsonElement json, string field) =>
        json.GetProperty("errors").GetProperty(field)[0].GetString()!;

    private static async Task AddClientPlanAsync(Session session, int planId, ClientPlanStatus status)
    {
        await session.App.WithDbAsync(async context =>
        {
            context.ClientPlans.Add(new ClientPlan { ClientId = session.ClientId, PlanId = planId, Status = status, CreatedAt = DateTime.UtcNow });
            await context.SaveChangesAsync();
        });
    }

    [Fact]
    public async Task A_full_plan_is_created_with_one_request_and_read_back_in_order()
    {
        await using var session = await StartAsync();

        using var created = await session.App.SendAsync(HttpMethod.Post, ApiRoutes.Plans, session.Trainer, Plan(session));
        var json = await created.ReadJsonAsync();
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        using var read = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.Plans}/{json.GetProperty("id").GetInt32()}", session.Trainer);
        var plan = await read.ReadJsonAsync();

        Assert.False(plan.GetProperty("isPreview").GetBoolean());
        Assert.False(plan.GetProperty("isPublished").GetBoolean());
        Assert.Equal(29.90m, plan.GetProperty("price").GetDecimal());
        Assert.Equal("Push / Pull / Legs", plan.GetProperty("splitTypeName").GetString());
        var workouts = plan.GetProperty("workouts");
        Assert.Equal(["Push", "Pull"], workouts.EnumerateArray().Select(item => item.GetProperty("name").GetString()!).ToArray());
        Assert.Equal([1, 2], workouts.EnumerateArray().Select(item => item.GetProperty("order").GetInt32()).ToArray());

        var push = workouts[0].GetProperty("exercises");
        Assert.Equal(["Potisak", "Zgib"], push.EnumerateArray().Select(item => item.GetProperty("exerciseName").GetString()!).ToArray());
        var sets = push[0].GetProperty("sets");
        Assert.Equal(["WarmUp", "Normal", "Normal"], sets.EnumerateArray().Select(item => item.GetProperty("setType").GetString()!).ToArray());
        Assert.Equal([1, 2, 3], sets.EnumerateArray().Select(item => item.GetProperty("order").GetInt32()).ToArray());
        Assert.Equal(2, sets[1].GetProperty("targetRir").GetInt32());
    }


    private static object PlanWithSets(Session session, params object[] sets) =>
        Plan(session, "Plan s rasponom", 29.90m, 8, Workout("Push", null, Item(session.ExerciseIds[0], null, sets)));

    private static JsonElement SetsOf(JsonElement plan) =>
        plan.GetProperty("workouts")[0].GetProperty("exercises")[0].GetProperty("sets");

    [Fact]
    public async Task A_rep_range_is_saved_and_a_fixed_number_has_no_upper_limit()
    {
        await using var session = await StartAsync();

        var id = await CreateAsync(session, body: PlanWithSets(session, Set(8, repsMax: 12), Set(10), Set(5, repsMax: 5)));

        using var read = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.Plans}/{id}", session.Trainer);
        var sets = SetsOf(await read.ReadJsonAsync());
        Assert.Equal([8, 10, 5], sets.EnumerateArray().Select(item => item.GetProperty("targetReps").GetInt32()).ToArray());
        Assert.Equal(12, sets[0].GetProperty("targetRepsMax").GetInt32());
        Assert.Equal(JsonValueKind.Null, sets[1].GetProperty("targetRepsMax").ValueKind);
        Assert.Equal(5, sets[2].GetProperty("targetRepsMax").GetInt32());
    }

    [Fact]
    public async Task An_upper_limit_below_the_lower_one_or_out_of_range_is_refused_under_its_field()
    {
        await using var session = await StartAsync();

        using var below = await session.App.SendAsync(HttpMethod.Post, ApiRoutes.Plans, session.Trainer, PlanWithSets(session, Set(10, repsMax: 9)));
        using var tooHigh = await session.App.SendAsync(HttpMethod.Post, ApiRoutes.Plans, session.Trainer, PlanWithSets(session, Set(10, repsMax: 101)));
        using var zero = await session.App.SendAsync(HttpMethod.Post, ApiRoutes.Plans, session.Trainer, PlanWithSets(session, Set(10, repsMax: 0)));

        const string field = "workouts[0].exercises[0].sets[0].targetRepsMax";
        Assert.Equal(HttpStatusCode.BadRequest, below.StatusCode);
        Assert.Equal(PlanMessages.RepsRange, FieldError(await below.ReadJsonAsync(), field));
        Assert.Equal(HttpStatusCode.BadRequest, tooHigh.StatusCode);
        Assert.Equal(PlanMessages.RepsMax, FieldError(await tooHigh.ReadJsonAsync(), field));
        Assert.Equal(HttpStatusCode.BadRequest, zero.StatusCode);
        Assert.Equal(PlanMessages.RepsMax, FieldError(await zero.ReadJsonAsync(), field));
    }

    [Fact]
    public async Task An_update_can_turn_a_fixed_number_into_a_range_and_back()
    {
        await using var session = await StartAsync();
        var id = await CreateAsync(session, body: PlanWithSets(session, Set(8)));
        using var created = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.Plans}/{id}", session.Trainer);
        var plan = await created.ReadJsonAsync();
        var workout = plan.GetProperty("workouts")[0];
        var item = workout.GetProperty("exercises")[0];

        object Body(int? repsMax) => Plan(session, "Plan s rasponom", 29.90m, 8, Workout(
            "Push",
            workout.GetProperty("id").GetInt32(),
            Item(session.ExerciseIds[0], item.GetProperty("id").GetInt32(), Set(8, repsMax: repsMax, id: item.GetProperty("sets")[0].GetProperty("id").GetInt32()))));

        using var toRange = await session.App.SendAsync(HttpMethod.Put, $"{ApiRoutes.Plans}/{id}", session.Trainer, Body(12));
        Assert.Equal(HttpStatusCode.OK, toRange.StatusCode);
        Assert.Equal(12, SetsOf(await toRange.ReadJsonAsync())[0].GetProperty("targetRepsMax").GetInt32());

        using var toFixed = await session.App.SendAsync(HttpMethod.Put, $"{ApiRoutes.Plans}/{id}", session.Trainer, Body(null));
        Assert.Equal(HttpStatusCode.OK, toFixed.StatusCode);
        Assert.Equal(JsonValueKind.Null, SetsOf(await toFixed.ReadJsonAsync())[0].GetProperty("targetRepsMax").ValueKind);
    }

    [Fact]
    public async Task Another_trainer_gets_403_on_every_write_and_404_on_an_unpublished_read()
    {
        await using var session = await StartAsync();
        var id = await CreateAsync(session);
        var route = $"{ApiRoutes.Plans}/{id}";

        foreach (var (method, path, body) in new (HttpMethod, string, object?)[]
        {
            (HttpMethod.Put, route, Plan(session, "Tuđi")),
            (HttpMethod.Post, $"{route}/publish", null),
            (HttpMethod.Post, $"{route}/unpublish", null),
            (HttpMethod.Delete, route, null),
        })
        {
            using var response = await session.App.SendAsync(method, path, session.Trainer2, body);
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            Assert.Equal(PlanMessages.NotOwner, (await response.ReadJsonAsync()).GetProperty("detail").GetString());
        }

        using var read = await session.App.SendAsync(HttpMethod.Get, route, session.Trainer2);
        Assert.Equal(HttpStatusCode.NotFound, read.StatusCode);
        using var clientRead = await session.App.SendAsync(HttpMethod.Get, route, session.Client);
        Assert.Equal(HttpStatusCode.NotFound, clientRead.StatusCode);
        using var adminRead = await session.App.SendAsync(HttpMethod.Get, route, session.Admin);
        Assert.Equal(HttpStatusCode.OK, adminRead.StatusCode);
    }

    [Fact]
    public async Task Clients_admins_and_anonymous_callers_cannot_write_plans()
    {
        await using var session = await StartAsync();

        using var client = await session.App.SendAsync(HttpMethod.Post, ApiRoutes.Plans, session.Client, Plan(session));
        Assert.Equal(HttpStatusCode.Forbidden, client.StatusCode);
        using var admin = await session.App.SendAsync(HttpMethod.Post, ApiRoutes.Plans, session.Admin, Plan(session));
        Assert.Equal(HttpStatusCode.Forbidden, admin.StatusCode);
        using var anonymous = await session.App.SendAsync(HttpMethod.Post, ApiRoutes.Plans, null, Plan(session));
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        using var list = await session.App.SendAsync(HttpMethod.Get, ApiRoutes.Plans, session.Client);
        Assert.Equal(HttpStatusCode.Forbidden, list.StatusCode);
    }

    [Fact]
    public async Task A_trainer_who_is_not_verified_can_only_read_unpublish_and_delete()
    {
        await using var session = await StartAsync();

        using var create = await session.App.SendAsync(HttpMethod.Post, ApiRoutes.Plans, session.Pending, Plan(session));
        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
        Assert.Equal(PlanMessages.TrainerNotVerified, (await create.ReadJsonAsync()).GetProperty("detail").GetString());

        // A plan that exists while the trainer is no longer verified.
        var id = await CreateAsync(session);
        await PublishAsync(session, id);
        await session.App.WithDbAsync(async context =>
        {
            (await context.TrainerVerifications.SingleAsync(item => item.TrainerId == session.TrainerId)).Status = TrainerVerificationStatus.Rejected;
            await context.SaveChangesAsync();
        });

        using var update = await session.App.SendAsync(HttpMethod.Put, $"{ApiRoutes.Plans}/{id}", session.Trainer, Plan(session, "Novi naziv"));
        Assert.Equal(HttpStatusCode.Forbidden, update.StatusCode);
        Assert.Equal(PlanMessages.TrainerNotVerified, (await update.ReadJsonAsync()).GetProperty("detail").GetString());
        using var unpublish = await session.App.SendAsync(HttpMethod.Post, $"{ApiRoutes.Plans}/{id}/unpublish", session.Trainer);
        Assert.Equal(HttpStatusCode.OK, unpublish.StatusCode);
        using var publish = await session.App.SendAsync(HttpMethod.Post, $"{ApiRoutes.Plans}/{id}/publish", session.Trainer);
        Assert.Equal(HttpStatusCode.Forbidden, publish.StatusCode);
        using var list = await session.App.SendAsync(HttpMethod.Get, ApiRoutes.Plans, session.Trainer);
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        using var delete = await session.App.SendAsync(HttpMethod.Delete, $"{ApiRoutes.Plans}/{id}", session.Trainer);
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
    }

    [Fact]
    public async Task Non_owners_get_a_preview_with_exercise_names_but_without_sets_reps_or_rest()
    {
        await using var session = await StartAsync();
        var id = await CreateAsync(session);
        await PublishAsync(session, id);

        foreach (var token in new[] { session.Client, session.Trainer2 })
        {
            using var response = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.Plans}/{id}", token);
            var raw = await response.Content.ReadAsStringAsync();
            var json = JsonDocument.Parse(raw).RootElement;

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.True(json.GetProperty("isPreview").GetBoolean());
            Assert.Equal("Moj plan", json.GetProperty("name").GetString());
            Assert.Equal("Push / Pull / Legs", json.GetProperty("splitTypeName").GetString());
            Assert.Equal(8, json.GetProperty("durationWeeks").GetInt32());
            Assert.Equal("Amar Test", json.GetProperty("trainerName").GetString());
            Assert.Equal(JsonValueKind.Null, json.GetProperty("averageRating").ValueKind);
            Assert.Equal(0, json.GetProperty("reviewCount").GetInt32());
            Assert.Equal(JsonValueKind.Null, json.GetProperty("activeClientCount").ValueKind);

            var workouts = json.GetProperty("workouts");
            Assert.Equal(["Push", "Pull"], workouts.EnumerateArray().Select(item => item.GetProperty("name").GetString()!).ToArray());
            Assert.Equal([2, 1], workouts.EnumerateArray().Select(item => item.GetProperty("exerciseCount").GetInt32()).ToArray());
            Assert.Equal(session.TrainerId, json.GetProperty("trainerId").GetInt32());

            var exercises = workouts.EnumerateArray().Select(item => item.GetProperty("exercises")).ToArray();
            Assert.Equal(["Potisak", "Zgib"], exercises[0].EnumerateArray().Select(item => item.GetProperty("exerciseName").GetString()!).ToArray());
            Assert.Equal(["Čučanj"], exercises[1].EnumerateArray().Select(item => item.GetProperty("exerciseName").GetString()!).ToArray());
            Assert.All(
                exercises.SelectMany(list => list.EnumerateArray()),
                item =>
                {
                    Assert.Equal("Grudi", item.GetProperty("muscleGroupName").GetString());
                    Assert.True(item.TryGetProperty("exerciseImageUrl", out _));
                    Assert.Equal(JsonValueKind.Null, item.GetProperty("sets").ValueKind);
                });
            foreach (var forbidden in new[] { "targetReps", "targetRepsMax", "targetRir", "setType", "isUnilateral", "rest" })
            {
                Assert.DoesNotContain(forbidden, raw, StringComparison.OrdinalIgnoreCase);
            }
        }

        using var owner = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.Plans}/{id}", session.Trainer);
        var ownerJson = await owner.ReadJsonAsync();
        Assert.False(ownerJson.GetProperty("isPreview").GetBoolean());
        Assert.Equal(3, ownerJson.GetProperty("workouts")[0].GetProperty("exercises")[0].GetProperty("sets").GetArrayLength());
        using var admin = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.Plans}/{id}", session.Admin);
        Assert.False((await admin.ReadJsonAsync()).GetProperty("isPreview").GetBoolean());
    }

    [Fact]
    public async Task A_published_plan_of_a_deactivated_trainer_is_hidden_from_other_users()
    {
        await using var session = await StartAsync();
        var id = await CreateAsync(session);
        await PublishAsync(session, id);
        await session.App.WithDbAsync(async context =>
        {
            (await context.Users.SingleAsync(user => user.Id == session.TrainerId)).IsActive = false;
            await context.SaveChangesAsync();
        });

        using var response = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.Plans}/{id}", session.Client);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        using var catalog = await session.App.SendAsync(HttpMethod.Get, ApiRoutes.PlanCatalog, session.Client);
        Assert.Equal(0, (await catalog.ReadJsonAsync()).GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task Update_changes_rows_in_place_and_keeps_their_ids()
    {
        await using var session = await StartAsync();
        var id = await CreateAsync(session);
        using var before = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.Plans}/{id}", session.Trainer);
        var plan = await before.ReadJsonAsync();
        var push = plan.GetProperty("workouts")[0];
        var pull = plan.GetProperty("workouts")[1];
        var pushId = push.GetProperty("id").GetInt32();
        var pullId = pull.GetProperty("id").GetInt32();
        var potisak = push.GetProperty("exercises")[0];
        var zgib = push.GetProperty("exercises")[1];
        var firstSetId = potisak.GetProperty("sets")[0].GetProperty("id").GetInt32();

        // Pull moves first, Push loses Zgib and its warm-up set, a new workout is added.
        var body = Plan(
            session, "Preimenovan", 39.90m, 10,
            Workout("Pull", pullId, Item(session.ExerciseIds[2], pull.GetProperty("exercises")[0].GetProperty("id").GetInt32())),
            Workout(
                "Push", pushId,
                Item(
                    session.ExerciseIds[0], potisak.GetProperty("id").GetInt32(),
                    Set(8, 1, id: potisak.GetProperty("sets")[1].GetProperty("id").GetInt32()))),
            Workout("Noge", null, Item(session.ExerciseIds[1])));

        using var response = await session.App.SendAsync(HttpMethod.Put, $"{ApiRoutes.Plans}/{id}", session.Trainer, body);
        var after = await response.ReadJsonAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Preimenovan", after.GetProperty("name").GetString());
        Assert.Equal(39.90m, after.GetProperty("price").GetDecimal());
        var workouts = after.GetProperty("workouts");
        Assert.Equal(["Pull", "Push", "Noge"], workouts.EnumerateArray().Select(item => item.GetProperty("name").GetString()!).ToArray());
        Assert.Equal(pullId, workouts[0].GetProperty("id").GetInt32());
        Assert.Equal(pushId, workouts[1].GetProperty("id").GetInt32());
        var pushAfter = workouts[1].GetProperty("exercises");
        Assert.Equal(1, pushAfter.GetArrayLength());
        Assert.Equal(potisak.GetProperty("id").GetInt32(), pushAfter[0].GetProperty("id").GetInt32());
        Assert.Equal(1, pushAfter[0].GetProperty("sets").GetArrayLength());
        Assert.Equal(1, pushAfter[0].GetProperty("sets")[0].GetProperty("targetRir").GetInt32());

        await session.App.WithDbAsync(async context =>
        {
            Assert.False(await context.PlanExerciseSets.AnyAsync(set => set.Id == firstSetId));
            Assert.False(await context.PlanExercises.AnyAsync(item => item.Id == zgib.GetProperty("id").GetInt32()));
            Assert.Equal(3, await context.PlanWorkouts.CountAsync(workout => workout.PlanId == id));
        });
    }

    [Fact]
    public async Task Update_refuses_ids_of_other_plans_and_workouts_that_logged_trainings_use()
    {
        await using var session = await StartAsync();
        var id = await CreateAsync(session);
        var otherId = await CreateAsync(session, name: "Drugi plan");
        using var read = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.Plans}/{id}", session.Trainer);
        var plan = await read.ReadJsonAsync();
        var pushId = plan.GetProperty("workouts")[0].GetProperty("id").GetInt32();
        using var otherRead = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.Plans}/{otherId}", session.Trainer);
        var foreignWorkoutId = (await otherRead.ReadJsonAsync()).GetProperty("workouts")[0].GetProperty("id").GetInt32();

        using var foreign = await session.App.SendAsync(
            HttpMethod.Put, $"{ApiRoutes.Plans}/{id}", session.Trainer,
            Plan(session, "Xx", 20m, 4, Workout("Push", foreignWorkoutId, Item(session.ExerciseIds[0]))));
        Assert.Equal(HttpStatusCode.BadRequest, foreign.StatusCode);
        Assert.Equal(PlanMessages.UnknownItem, FieldError(await foreign.ReadJsonAsync(), "workouts[0].id"));

        using var twice = await session.App.SendAsync(
            HttpMethod.Put, $"{ApiRoutes.Plans}/{id}", session.Trainer,
            Plan(session, "Xx", 20m, 4, Workout("Aa", pushId, Item(session.ExerciseIds[0])), Workout("Bb", pushId, Item(session.ExerciseIds[0]))));
        Assert.Equal(HttpStatusCode.BadRequest, twice.StatusCode);

        using var onCreate = await session.App.SendAsync(
            HttpMethod.Post, ApiRoutes.Plans, session.Trainer,
            Plan(session, "Xx", 20m, 4, Workout("Aa", pushId, Item(session.ExerciseIds[0]))));
        Assert.Equal(HttpStatusCode.BadRequest, onCreate.StatusCode);

        await session.App.WithDbAsync(async context =>
        {
            context.WorkoutLogs.Add(new WorkoutLog
            {
                UserId = session.ClientId,
                PlanWorkoutId = pushId,
                Name = "Push",
                Status = WorkoutLogStatus.Completed,
                StartedAt = DateTime.UtcNow,
                CreatedAt = DateTime.UtcNow,
            });
            await context.SaveChangesAsync();
        });

        using var removed = await session.App.SendAsync(
            HttpMethod.Put, $"{ApiRoutes.Plans}/{id}", session.Trainer,
            Plan(session, "Xx", 20m, 4, Workout("Pull", plan.GetProperty("workouts")[1].GetProperty("id").GetInt32(), Item(session.ExerciseIds[2]))));
        Assert.Equal(HttpStatusCode.Conflict, removed.StatusCode);
        Assert.Contains("Push", (await removed.ReadJsonAsync()).GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Invalid_input_is_rejected_with_a_message_per_nested_field()
    {
        await using var session = await StartAsync();
        var body = new
        {
            name = "A",
            splitTypeId = 0,
            durationWeeks = 53,
            price = 1.99m,
            workouts = new[]
            {
                new
                {
                    id = (int?)null,
                    name = "B",
                    exercises = new[]
                    {
                        new
                        {
                            id = (int?)null,
                            exerciseId = 0,
                            sets = new[] { new { id = (int?)null, setType = "Normal", targetReps = 0, targetRir = (int?)11, isUnilateral = false } },
                        },
                    },
                },
            },
        };

        using var response = await session.App.SendAsync(HttpMethod.Post, ApiRoutes.Plans, session.Trainer, body);
        var json = await response.ReadJsonAsync();

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(PlanMessages.NameLength, FieldError(json, "name"));
        Assert.Equal(PlanMessages.SplitTypeRequired, FieldError(json, "splitTypeId"));
        Assert.Equal(PlanMessages.Weeks, FieldError(json, "durationWeeks"));
        Assert.Equal(PlanMessages.Price, FieldError(json, "price"));
        Assert.Equal(PlanMessages.WorkoutName, FieldError(json, "workouts[0].name"));
        Assert.Equal(PlanMessages.ExerciseRequired, FieldError(json, "workouts[0].exercises[0].exerciseId"));
        Assert.Equal(PlanMessages.Reps, FieldError(json, "workouts[0].exercises[0].sets[0].targetReps"));
        Assert.Equal(PlanMessages.Rir, FieldError(json, "workouts[0].exercises[0].sets[0].targetRir"));
    }

    [Fact]
    public async Task Structure_limits_and_empty_lists_are_refused()
    {
        await using var session = await StartAsync();
        var many = Enumerable.Range(1, PlanLimits.MaxWorkouts + 1)
            .Select(index => Workout($"Trening {index}", null, Item(session.ExerciseIds[0])))
            .ToArray();

        using var tooMany = await session.App.SendAsync(HttpMethod.Post, ApiRoutes.Plans, session.Trainer, Plan(session, "Plan", 20m, 4, many));
        Assert.Equal(HttpStatusCode.BadRequest, tooMany.StatusCode);
        Assert.Equal(PlanMessages.WorkoutsRequired, FieldError(await tooMany.ReadJsonAsync(), "workouts"));

        using var noExercises = await session.App.SendAsync(
            HttpMethod.Post, ApiRoutes.Plans, session.Trainer, Plan(session, "Plan", 20m, 4, new { name = "Push", exercises = Array.Empty<object>() }));
        Assert.Equal(PlanMessages.ExercisesRequired, FieldError(await noExercises.ReadJsonAsync(), "workouts[0].exercises"));

        using var noSets = await session.App.SendAsync(
            HttpMethod.Post, ApiRoutes.Plans, session.Trainer,
            Plan(session, "Plan", 20m, 4, Workout("Push", null, new { exerciseId = session.ExerciseIds[0], sets = Array.Empty<object>() })));
        Assert.Equal(PlanMessages.SetsRequired, FieldError(await noSets.ReadJsonAsync(), "workouts[0].exercises[0].sets"));

        using var minimum = await session.App.SendAsync(HttpMethod.Post, ApiRoutes.Plans, session.Trainer, Plan(session, "Plan", PlanLimits.MinPrice, 1));
        Assert.Equal(HttpStatusCode.Created, minimum.StatusCode);
    }

    [Fact]
    public async Task Unknown_split_types_and_exercises_that_are_not_visible_are_refused()
    {
        await using var session = await StartAsync();

        using var hidden = await session.App.SendAsync(
            HttpMethod.Post, ApiRoutes.Plans, session.Trainer,
            Plan(session, "Plan", 20m, 4, Workout("Push", null, Item(session.ExerciseIds[0]), Item(session.HiddenExerciseId))));
        Assert.Equal(HttpStatusCode.BadRequest, hidden.StatusCode);
        Assert.Equal(PlanMessages.ExerciseMissing, FieldError(await hidden.ReadJsonAsync(), "workouts[0].exercises[1].exerciseId"));

        // The same exercise is fine for its creator.
        using var own = await session.App.SendAsync(
            HttpMethod.Post, ApiRoutes.Plans, session.Trainer2,
            Plan(session, "Plan", 20m, 4, Workout("Push", null, Item(session.HiddenExerciseId))));
        Assert.Equal(HttpStatusCode.Created, own.StatusCode);

        using var split = await session.App.SendAsync(
            HttpMethod.Post, ApiRoutes.Plans, session.Trainer,
            new { name = "Plan", splitTypeId = 9999, durationWeeks = 4, price = 20m, workouts = new[] { Workout("Push", null, Item(session.ExerciseIds[0])) } });
        Assert.Equal(HttpStatusCode.BadRequest, split.StatusCode);
        Assert.Equal(PlanMessages.SplitTypeMissing, FieldError(await split.ReadJsonAsync(), "splitTypeId"));
    }

    [Fact]
    public async Task Delete_is_blocked_while_a_purchase_is_active_and_is_a_soft_delete_otherwise()
    {
        await using var session = await StartAsync();
        var id = await CreateAsync(session);
        await PublishAsync(session, id);
        await AddClientPlanAsync(session, id, ClientPlanStatus.Confirmed);

        using var blocked = await session.App.SendAsync(HttpMethod.Delete, $"{ApiRoutes.Plans}/{id}", session.Trainer);
        Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);
        Assert.Contains("1", (await blocked.ReadJsonAsync()).GetProperty("detail").GetString());

        await session.App.WithDbAsync(async context =>
        {
            (await context.ClientPlans.SingleAsync()).Status = ClientPlanStatus.Cancelled;
            await context.SaveChangesAsync();
        });

        using var deleted = await session.App.SendAsync(HttpMethod.Delete, $"{ApiRoutes.Plans}/{id}", session.Trainer);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        using var read = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.Plans}/{id}", session.Trainer);
        Assert.Equal(HttpStatusCode.NotFound, read.StatusCode);
        using var list = await session.App.SendAsync(HttpMethod.Get, ApiRoutes.Plans, session.Trainer);
        Assert.Equal(0, (await list.ReadJsonAsync()).GetProperty("totalCount").GetInt32());
        using var catalog = await session.App.SendAsync(HttpMethod.Get, ApiRoutes.PlanCatalog, session.Client);
        Assert.Equal(0, (await catalog.ReadJsonAsync()).GetProperty("totalCount").GetInt32());

        await session.App.WithDbAsync(async context =>
        {
            var plan = await context.Plans.SingleAsync(item => item.Id == id);
            Assert.True(plan.IsDeleted);
            Assert.False(plan.IsPublished);
            Assert.True(await context.PlanWorkouts.AnyAsync(workout => workout.PlanId == id));
        });
    }

    [Fact]
    public async Task The_own_list_is_paged_searchable_newest_first_and_carries_counts_only()
    {
        await using var session = await StartAsync();
        var first = await CreateAsync(session, name: "Snaga");
        await CreateAsync(session, name: "Masa");
        await CreateAsync(session, session.Trainer2, name: "Tuđi plan");
        await PublishAsync(session, first);
        await AddClientPlanAsync(session, first, ClientPlanStatus.Pending);

        using var all = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.Plans}?pageSize=1000", session.Trainer);
        var json = await all.ReadJsonAsync();
        Assert.Equal(PagingConstants.MaxPageSize, json.GetProperty("pageSize").GetInt32());
        Assert.Equal(2, json.GetProperty("totalCount").GetInt32());
        var items = json.GetProperty("items");
        Assert.Equal(["Masa", "Snaga"], items.EnumerateArray().Select(item => item.GetProperty("name").GetString()!).ToArray());
        Assert.Equal(2, items[0].GetProperty("workoutCount").GetInt32());
        Assert.Equal(1, items[1].GetProperty("activeClientCount").GetInt32());
        Assert.False(items[0].TryGetProperty("workouts", out _));

        using var search = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.Plans}?search=Sna", session.Trainer);
        Assert.Equal(1, (await search.ReadJsonAsync()).GetProperty("totalCount").GetInt32());
        using var drafts = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.Plans}?isPublished=false", session.Trainer);
        Assert.Equal(1, (await drafts.ReadJsonAsync()).GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task The_catalog_lists_published_plans_and_filters_and_sorts_them()
    {
        await using var session = await StartAsync();
        var cheap = await CreateAsync(session, body: Plan(session, "Jeftin", 10m, 4));
        var mid = await CreateAsync(session, body: Plan(session, "Srednji", 30m, 8));
        var dear = await CreateAsync(session, session.Trainer2, Plan(session, "Skup", 90m, 12));
        await CreateAsync(session, body: Plan(session, "Neobjavljen", 20m, 6));
        await PublishAsync(session, cheap);
        await PublishAsync(session, mid);
        await PublishAsync(session, dear, session.Trainer2);

        // Ratings: "Skup" 5 and 4 (average 4.5), "Jeftin" 3.
        await session.App.WithDbAsync(async context =>
        {
            foreach (var (planId, rating) in new[] { (dear, 5), (dear, 4), (cheap, 3) })
            {
                var clientPlan = new ClientPlan { ClientId = session.ClientId, PlanId = planId, Status = ClientPlanStatus.Completed, CreatedAt = DateTime.UtcNow };
                context.Reviews.Add(new Review { ClientPlan = clientPlan, Rating = rating, CreatedAt = DateTime.UtcNow });
            }

            await context.SaveChangesAsync();
        });

        async Task<string[]> NamesAsync(string query)
        {
            using var response = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.PlanCatalog}{query}", session.Client);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return (await response.ReadJsonAsync()).GetProperty("items").EnumerateArray().Select(item => item.GetProperty("name").GetString()!).ToArray();
        }

        Assert.Equal(["Skup", "Srednji", "Jeftin"], await NamesAsync(string.Empty));
        Assert.Equal(["Skup", "Jeftin", "Srednji"], await NamesAsync("?sort=Rating"));
        Assert.Equal(["Jeftin", "Srednji", "Skup"], await NamesAsync("?sort=PriceAscending"));
        Assert.Equal(["Skup", "Srednji", "Jeftin"], await NamesAsync("?sort=PriceDescending"));
        Assert.Equal(["Srednji", "Skup"], await NamesAsync("?minPrice=20&sort=PriceAscending"));
        Assert.Equal(["Jeftin"], await NamesAsync("?maxPrice=20"));
        Assert.Equal(["Srednji", "Skup"], await NamesAsync("?minWeeks=8&sort=PriceAscending"));
        Assert.Equal(["Jeftin"], await NamesAsync("?maxWeeks=7"));
        Assert.Equal(["Srednji"], await NamesAsync("?search=Sred"));
        Assert.Equal(["Skup", "Srednji", "Jeftin"], await NamesAsync($"?splitTypeId={session.SplitTypeId}"));
        Assert.Empty(await NamesAsync("?splitTypeId=9999"));

        using var rated = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.PlanCatalog}?sort=Rating", session.Client);
        var items = (await rated.ReadJsonAsync()).GetProperty("items");
        Assert.Equal(4.5, items[0].GetProperty("averageRating").GetDouble());
        Assert.Equal(2, items[0].GetProperty("reviewCount").GetInt32());
        Assert.Equal(JsonValueKind.Null, items[2].GetProperty("averageRating").ValueKind);
        Assert.Equal("Amar Test", items[0].GetProperty("trainerName").GetString());
        Assert.False(items[0].TryGetProperty("workouts", out _));

        using var badRange = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.PlanCatalog}?minPrice=50&maxPrice=10", session.Client);
        Assert.Equal(HttpStatusCode.BadRequest, badRange.StatusCode);
        Assert.Equal(PlanMessages.PriceRange, FieldError(await badRange.ReadJsonAsync(), "minPrice"));
    }

    [Fact]
    public async Task The_catalog_filters_by_trainer_and_carries_the_trainer_id()
    {
        await using var session = await StartAsync();
        await PublishAsync(session, await CreateAsync(session, name: "Plan prvog"));
        var otherId = await CreateAsync(session, session.Trainer2, name: "Plan drugog");
        await PublishAsync(session, otherId, session.Trainer2);

        using var response = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.PlanCatalog}?trainerId={session.TrainerId}", session.Client);
        var items = (await response.ReadJsonAsync()).GetProperty("items");

        Assert.Equal(1, items.GetArrayLength());
        Assert.Equal("Plan prvog", items[0].GetProperty("name").GetString());
        Assert.Equal(session.TrainerId, items[0].GetProperty("trainerId").GetInt32());
    }

    [Fact]
    public async Task The_trainer_profile_shows_rating_and_published_plans_and_no_contact_data()
    {
        await using var session = await StartAsync();
        var first = await CreateAsync(session, name: "Prvi");
        await PublishAsync(session, first);
        await CreateAsync(session, name: "Nacrt");
        await session.App.WithDbAsync(async context =>
        {
            foreach (var rating in new[] { 5, 4, 4 })
            {
                var clientPlan = new ClientPlan { ClientId = session.ClientId, PlanId = first, Status = ClientPlanStatus.Completed, CreatedAt = DateTime.UtcNow };
                context.Reviews.Add(new Review { ClientPlan = clientPlan, Rating = rating, CreatedAt = DateTime.UtcNow });
            }

            (await context.Users.SingleAsync(user => user.Id == session.TrainerId)).Bio = "Certificirani trener.";
            await context.SaveChangesAsync();
        });

        using var response = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.Trainers}/{session.TrainerId}", session.Client);
        var raw = await response.Content.ReadAsStringAsync();
        var json = JsonDocument.Parse(raw).RootElement;

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Amar Test", json.GetProperty("name").GetString());
        Assert.Equal("Certificirani trener.", json.GetProperty("bio").GetString());
        Assert.Equal(4.3, json.GetProperty("averageRating").GetDouble());
        Assert.Equal(3, json.GetProperty("reviewCount").GetInt32());
        Assert.Equal(1, json.GetProperty("publishedPlanCount").GetInt32());
        foreach (var forbidden in new[] { "email", "phone", "username", "passwordHash", "example.com" })
        {
            Assert.DoesNotContain(forbidden, raw, StringComparison.OrdinalIgnoreCase);
        }

        using var admin = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.Trainers}/{session.TrainerId}", session.Admin);
        Assert.Equal(HttpStatusCode.OK, admin.StatusCode);
    }

    [Fact]
    public async Task A_trainer_without_reviews_has_no_rating()
    {
        await using var session = await StartAsync();
        var trainer2Id = await session.App.UserIdAsync("trainer2");

        using var response = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.Trainers}/{trainer2Id}", session.Client);
        var json = await response.ReadJsonAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(JsonValueKind.Null, json.GetProperty("averageRating").ValueKind);
        Assert.Equal(0, json.GetProperty("reviewCount").GetInt32());
        Assert.Equal(0, json.GetProperty("publishedPlanCount").GetInt32());
    }

    [Fact]
    public async Task The_trainer_profile_is_404_for_a_client_an_inactive_an_unverified_and_a_missing_trainer()
    {
        await using var session = await StartAsync();
        var pendingId = await session.App.UserIdAsync("trainer3");
        var trainer2Id = await session.App.UserIdAsync("trainer2");
        await session.App.WithDbAsync(async context =>
        {
            (await context.Users.SingleAsync(user => user.Id == trainer2Id)).IsActive = false;
            await context.SaveChangesAsync();
        });

        foreach (var id in new[] { session.ClientId, pendingId, trainer2Id, 99999 })
        {
            using var response = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.Trainers}/{id}", session.Client);
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Equal(PlanMessages.TrainerNotFound, (await response.ReadJsonAsync()).GetProperty("detail").GetString());
        }

        using var asTrainer = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.Trainers}/{session.TrainerId}", session.Trainer);
        Assert.Equal(HttpStatusCode.Forbidden, asTrainer.StatusCode);
        using var anonymous = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.Trainers}/{session.TrainerId}", null);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
    }

    [Fact]
    public async Task The_catalog_is_for_clients_and_admins_and_caps_the_page_size()
    {
        await using var session = await StartAsync();
        for (var index = 0; index < 3; index++)
        {
            await PublishAsync(session, await CreateAsync(session, name: $"Plan {index}"));
        }

        using var trainer = await session.App.SendAsync(HttpMethod.Get, ApiRoutes.PlanCatalog, session.Trainer);
        Assert.Equal(HttpStatusCode.Forbidden, trainer.StatusCode);
        using var anonymous = await session.App.SendAsync(HttpMethod.Get, ApiRoutes.PlanCatalog, null);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        using var admin = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.PlanCatalog}?pageSize=100000&page=0", session.Admin);
        var json = await admin.ReadJsonAsync();
        Assert.Equal(PagingConstants.MaxPageSize, json.GetProperty("pageSize").GetInt32());
        Assert.Equal(1, json.GetProperty("page").GetInt32());
        Assert.Equal(3, json.GetProperty("items").GetArrayLength());
    }
}
