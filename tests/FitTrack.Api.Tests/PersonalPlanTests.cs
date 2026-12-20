using System.Net;
using FitTrack.Api.Constants;
using FitTrack.Api.Data.Seeding;
using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;
using Microsoft.EntityFrameworkCore;

namespace FitTrack.Api.Tests;

public sealed class PersonalPlanTests
{
    private sealed record Session(
        TestApp App,
        string Admin,
        string Client,
        string Client2,
        string Trainer,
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
        var client2 = await app.RegisterAsync("client2");
        var trainer = await app.RegisterAsync("trainer1", "trainer");
        await app.RegisterAsync("boss");

        var splitTypeId = 0;
        var exerciseIds = new int[3];
        var hiddenId = 0;
        await app.WithDbAsync(async context =>
        {
            var admin = await context.Roles.SingleAsync(role => role.Name == AppRoles.Admin);
            (await context.Users.SingleAsync(user => user.Username == "boss")).RoleId = admin.Id;
            var trainerId = (await context.Users.SingleAsync(user => user.Username == "trainer1")).Id;
            (await context.TrainerVerifications.SingleAsync(item => item.TrainerId == trainerId)).Status = TrainerVerificationStatus.Verified;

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
                CreatedById = trainerId,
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
        return new Session(app, adminToken, client, client2, trainer, splitTypeId, exerciseIds, hiddenId);
    }

    private static object Set(int reps = 8, int? repsMax = null, int? rir = 2, bool unilateral = false, int? id = null) =>
        new { id, setType = nameof(SetType.Normal), targetReps = reps, targetRepsMax = repsMax, targetRir = rir, isUnilateral = unilateral };

    private static object Item(int exerciseId, int? id = null, params object[] sets) =>
        new { id, exerciseId, sets = sets.Length == 0 ? new[] { Set() } : sets };

    private static object Workout(string name, int? id = null, params object[] exercises) =>
        new { id, name, exercises };

    private static object Body(Session session, string name = "Moj plan", params object[] workouts) => new
    {
        name,
        description = "Za kućni trening.",
        splitTypeId = session.SplitTypeId,
        workouts = workouts.Length == 0 ? [Workout("Dan A", null, Item(session.ExerciseIds[0], null, Set(6, 8, 2, true)))] : workouts,
    };

    private static Task<HttpResponseMessage> CreateAsync(Session session, object? plan = null, string? token = null, string name = "Moj plan") =>
        session.App.SendAsync(HttpMethod.Post, ApiRoutes.PersonalPlans, token ?? session.Client, plan ?? Body(session, name));

    private static async Task<int> CreateIdAsync(Session session, string name = "Moj plan", string? token = null)
    {
        using var response = await CreateAsync(session, token: token, name: name);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.ReadJsonAsync()).GetProperty("id").GetInt32();
    }

    private static async Task<Plan> LoadAsync(Session session, int id)
    {
        Plan? plan = null;
        await session.App.WithDbAsync(async context => plan = await context.Plans.AsNoTracking().SingleAsync(item => item.Id == id));
        return plan!;
    }

    [Fact]
    public async Task A_client_creates_reads_lists_updates_and_deletes_an_own_plan()
    {
        await using var session = await StartAsync();

        using var created = await CreateAsync(session, name: "Snaga kod kuće");
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var json = await created.ReadJsonAsync();
        var id = json.GetProperty("id").GetInt32();
        var workout = json.GetProperty("workouts")[0];
        var set = workout.GetProperty("exercises")[0].GetProperty("sets")[0];
        Assert.Equal("Snaga kod kuće", json.GetProperty("name").GetString());
        Assert.Equal("Push / Pull / Legs", json.GetProperty("splitTypeName").GetString());
        Assert.Equal(8, set.GetProperty("targetRepsMax").GetInt32());
        Assert.True(set.GetProperty("isUnilateral").GetBoolean());

        var stored = await LoadAsync(session, id);
        Assert.Null(stored.TrainerId);
        Assert.Null(stored.DurationWeeks);
        Assert.Equal((await session.App.UserIdAsync("client1")), stored.OwnerClientId);
        Assert.False(stored.IsTemplate);
        Assert.False(stored.IsPublished);
        Assert.Equal(0m, stored.Price);

        using var list = await session.App.SendAsync(HttpMethod.Get, ApiRoutes.PersonalPlans, session.Client);
        var items = (await list.ReadJsonAsync()).GetProperty("items");
        Assert.Equal(1, items.GetArrayLength());
        Assert.Equal(1, items[0].GetProperty("workoutCount").GetInt32());

        var workoutId = workout.GetProperty("id").GetInt32();
        var exerciseId = workout.GetProperty("exercises")[0].GetProperty("id").GetInt32();
        var setId = set.GetProperty("id").GetInt32();
        var update = Body(
            session,
            "Preimenovan",
            Workout("Dan B", workoutId, Item(session.ExerciseIds[0], exerciseId, Set(10, null, 1, false, setId))),
            Workout("Dan C", null, Item(session.ExerciseIds[1])));
        using var updated = await session.App.SendAsync(HttpMethod.Put, $"{ApiRoutes.PersonalPlans}/{id}", session.Client, update);
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        var updatedJson = await updated.ReadJsonAsync();
        Assert.Equal("Preimenovan", updatedJson.GetProperty("name").GetString());
        Assert.Equal(2, updatedJson.GetProperty("workouts").GetArrayLength());
        Assert.Equal(workoutId, updatedJson.GetProperty("workouts")[0].GetProperty("id").GetInt32());

        using var deleted = await session.App.SendAsync(HttpMethod.Delete, $"{ApiRoutes.PersonalPlans}/{id}", session.Client);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.True((await LoadAsync(session, id)).IsDeleted);
        using var gone = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.PersonalPlans}/{id}", session.Client);
        Assert.Equal(HttpStatusCode.NotFound, gone.StatusCode);
    }

    [Fact]
    public async Task List_is_searched_newest_first_and_paged()
    {
        await using var session = await StartAsync();
        await CreateIdAsync(session, "Noge");
        await CreateIdAsync(session, "Ruke");
        await CreateIdAsync(session, "Noge i leđa");

        using var all = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.PersonalPlans}?pageSize=1000", session.Client);
        using var search = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.PersonalPlans}?search=Noge", session.Client);

        var allJson = await all.ReadJsonAsync();
        Assert.Equal(PagingConstants.MaxPageSize, allJson.GetProperty("pageSize").GetInt32());
        Assert.Equal("Noge i leđa", allJson.GetProperty("items")[0].GetProperty("name").GetString());
        Assert.Equal(2, (await search.ReadJsonAsync()).GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task Only_clients_may_use_the_endpoints()
    {
        await using var session = await StartAsync();
        var id = await CreateIdAsync(session);

        foreach (var token in new[] { session.Trainer, session.Admin })
        {
            using var list = await session.App.SendAsync(HttpMethod.Get, ApiRoutes.PersonalPlans, token);
            using var get = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.PersonalPlans}/{id}", token);
            using var create = await CreateAsync(session, token: token);
            using var delete = await session.App.SendAsync(HttpMethod.Delete, $"{ApiRoutes.PersonalPlans}/{id}", token);
            Assert.All([list, get, create, delete], response => Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode));
        }

        using var anonymous = await session.App.Client.GetAsync(ApiRoutes.PersonalPlans);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.False((await LoadAsync(session, id)).IsDeleted);
    }

    [Fact]
    public async Task A_plan_of_another_client_does_not_exist_for_the_caller()
    {
        await using var session = await StartAsync();
        var id = await CreateIdAsync(session);

        using var get = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.PersonalPlans}/{id}", session.Client2);
        using var put = await session.App.SendAsync(HttpMethod.Put, $"{ApiRoutes.PersonalPlans}/{id}", session.Client2, Body(session, "Tuđe"));
        using var delete = await session.App.SendAsync(HttpMethod.Delete, $"{ApiRoutes.PersonalPlans}/{id}", session.Client2);
        using var list = await session.App.SendAsync(HttpMethod.Get, ApiRoutes.PersonalPlans, session.Client2);

        Assert.All([get, put, delete], response => Assert.Equal(HttpStatusCode.NotFound, response.StatusCode));
        Assert.Equal(0, (await list.ReadJsonAsync()).GetProperty("totalCount").GetInt32());
        var stored = await LoadAsync(session, id);
        Assert.Equal("Moj plan", stored.Name);
        Assert.False(stored.IsDeleted);
    }

    [Fact]
    public async Task The_owner_comes_from_the_token_and_not_from_the_body()
    {
        await using var session = await StartAsync();
        var otherId = await session.App.UserIdAsync("client2");
        var body = new
        {
            name = "Pokušaj",
            splitTypeId = session.SplitTypeId,
            ownerClientId = otherId,
            trainerId = 1,
            price = 50,
            isPublished = true,
            workouts = new[] { Workout("Dan A", null, Item(session.ExerciseIds[0])) },
        };

        using var response = await CreateAsync(session, body);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var stored = await LoadAsync(session, (await response.ReadJsonAsync()).GetProperty("id").GetInt32());
        Assert.Equal(await session.App.UserIdAsync("client1"), stored.OwnerClientId);
        Assert.Null(stored.TrainerId);
        Assert.Equal(0m, stored.Price);
        Assert.False(stored.IsPublished);
    }

    [Fact]
    public async Task The_twenty_first_plan_is_refused_and_a_deleted_plan_frees_its_slot()
    {
        await using var session = await StartAsync();
        var first = 0;
        for (var index = 1; index <= PlanLimits.MaxPersonalPlans; index++)
        {
            var id = await CreateIdAsync(session, $"Plan {index}");
            first = first == 0 ? id : first;
        }

        using var refused = await CreateAsync(session, name: "Višak");
        using var other = await CreateAsync(session, token: session.Client2, name: "Drugi klijent");
        using var deleted = await session.App.SendAsync(HttpMethod.Delete, $"{ApiRoutes.PersonalPlans}/{first}", session.Client);
        using var again = await CreateAsync(session, name: "Opet");

        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Contains("Možete imati najviše 20 vlastitih planova.", await refused.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Created, other.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal(HttpStatusCode.Created, again.StatusCode);
        await session.App.WithDbAsync(async context =>
            Assert.Equal(PlanLimits.MaxPersonalPlans, await context.Plans.CountAsync(plan => plan.OwnerClientId != null && !plan.IsDeleted && plan.Name != "Drugi klijent")));
    }

    [Fact]
    public async Task Input_is_validated_with_messages_under_the_fields()
    {
        await using var session = await StartAsync();

        using var noName = await CreateAsync(session, new { name = " ", splitTypeId = session.SplitTypeId, workouts = new[] { Workout("A1", null, Item(session.ExerciseIds[0])) } });
        using var noSplit = await CreateAsync(session, new { name = "Plan", splitTypeId = 0, workouts = new[] { Workout("A1", null, Item(session.ExerciseIds[0])) } });
        using var unknownSplit = await CreateAsync(session, new { name = "Plan", splitTypeId = 9999, workouts = new[] { Workout("A1", null, Item(session.ExerciseIds[0])) } });
        using var noWorkouts = await CreateAsync(session, new { name = "Plan", splitTypeId = session.SplitTypeId, workouts = Array.Empty<object>() });
        using var hiddenExercise = await CreateAsync(session, new { name = "Plan", splitTypeId = session.SplitTypeId, workouts = new[] { Workout("A1", null, Item(session.HiddenExerciseId)) } });
        using var badRange = await CreateAsync(session, new { name = "Plan", splitTypeId = session.SplitTypeId, workouts = new[] { Workout("A1", null, Item(session.ExerciseIds[0], null, Set(10, 5))) } });
        using var idOnCreate = await CreateAsync(session, new { name = "Plan", splitTypeId = session.SplitTypeId, workouts = new[] { Workout("A1", 5, Item(session.ExerciseIds[0])) } });

        Assert.All(
            [noName, noSplit, unknownSplit, noWorkouts, hiddenExercise, badRange, idOnCreate],
            response => Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode));
        Assert.Contains(PlanMessages.NameLength, await noName.Content.ReadAsStringAsync());
        Assert.Contains(PlanMessages.SplitTypeRequired, await noSplit.Content.ReadAsStringAsync());
        Assert.Contains(PlanMessages.SplitTypeMissing, await unknownSplit.Content.ReadAsStringAsync());
        Assert.Contains(PlanMessages.WorkoutsRequired, await noWorkouts.Content.ReadAsStringAsync());
        Assert.Contains(PlanMessages.ExerciseMissing, await hiddenExercise.Content.ReadAsStringAsync());
        Assert.Contains(PlanMessages.RepsRange, await badRange.Content.ReadAsStringAsync());
        Assert.Contains(PlanMessages.UnknownItem, await idOnCreate.Content.ReadAsStringAsync());
        await session.App.WithDbAsync(async context => Assert.Empty(await context.Plans.Where(plan => plan.OwnerClientId != null).ToListAsync()));
    }

    [Fact]
    public async Task Delete_is_refused_while_a_workout_of_the_plan_is_in_progress()
    {
        await using var session = await StartAsync();
        var id = await CreateIdAsync(session);
        var clientId = await session.App.UserIdAsync("client1");
        var logId = 0;
        await session.App.WithDbAsync(async context =>
        {
            var workoutId = (await context.PlanWorkouts.SingleAsync(workout => workout.PlanId == id)).Id;
            var log = new WorkoutLog
            {
                UserId = clientId,
                PlanWorkoutId = workoutId,
                Name = "Dan A",
                Status = WorkoutLogStatus.InProgress,
                StartedAt = DateTime.UtcNow,
                CreatedAt = DateTime.UtcNow,
            };
            context.WorkoutLogs.Add(log);
            await context.SaveChangesAsync();
            logId = log.Id;
        });

        using var blocked = await session.App.SendAsync(HttpMethod.Delete, $"{ApiRoutes.PersonalPlans}/{id}", session.Client);
        Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);
        Assert.Contains("„Dan A“", await blocked.Content.ReadAsStringAsync());
        Assert.False((await LoadAsync(session, id)).IsDeleted);

        await session.App.WithDbAsync(async context =>
        {
            (await context.WorkoutLogs.SingleAsync(log => log.Id == logId)).Status = WorkoutLogStatus.Completed;
            await context.SaveChangesAsync();
        });
        using var allowed = await session.App.SendAsync(HttpMethod.Delete, $"{ApiRoutes.PersonalPlans}/{id}", session.Client);
        Assert.Equal(HttpStatusCode.NoContent, allowed.StatusCode);
    }

    [Fact]
    public async Task A_workout_with_a_logged_session_cannot_be_removed_by_an_update()
    {
        await using var session = await StartAsync();
        var id = await CreateIdAsync(session);
        var clientId = await session.App.UserIdAsync("client1");
        await session.App.WithDbAsync(async context =>
        {
            var workoutId = (await context.PlanWorkouts.SingleAsync(workout => workout.PlanId == id)).Id;
            context.WorkoutLogs.Add(new WorkoutLog
            {
                UserId = clientId,
                PlanWorkoutId = workoutId,
                Name = "Dan A",
                Status = WorkoutLogStatus.Completed,
                StartedAt = DateTime.UtcNow,
                CreatedAt = DateTime.UtcNow,
            });
            await context.SaveChangesAsync();
        });

        using var response = await session.App.SendAsync(
            HttpMethod.Put,
            $"{ApiRoutes.PersonalPlans}/{id}",
            session.Client,
            Body(session, "Isti plan", Workout("Novi dan", null, Item(session.ExerciseIds[1]))));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task An_own_plan_never_reaches_the_marketplace_or_other_users()
    {
        await using var session = await StartAsync();
        var id = await CreateIdAsync(session);
        var trainerId = await session.App.UserIdAsync("trainer1");

        string[] reads = [ApiRoutes.PlanCatalog, $"{ApiRoutes.PlanCatalog}?search=Moj", ApiRoutes.Plans];
        foreach (var path in reads)
        {
            foreach (var token in new[] { session.Client, session.Client2, session.Trainer, session.Admin })
            {
                using var response = await session.App.SendAsync(HttpMethod.Get, path, token);
                if (response.StatusCode == HttpStatusCode.OK)
                {
                    Assert.Equal(0, (await response.ReadJsonAsync()).GetProperty("totalCount").GetInt32());
                }
            }
        }

        foreach (var token in new[] { session.Client, session.Client2, session.Trainer, session.Admin })
        {
            using var details = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.Plans}/{id}", token);
            Assert.Equal(HttpStatusCode.NotFound, details.StatusCode);
        }

        using var profile = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.Trainers}/{trainerId}", session.Client);
        Assert.Equal(0, (await profile.ReadJsonAsync()).GetProperty("publishedPlanCount").GetInt32());
        using var buy = await session.App.SendAsync(HttpMethod.Post, ApiRoutes.ClientPlans, session.Client2, new { planId = id });
        Assert.Equal(HttpStatusCode.NotFound, buy.StatusCode);
        using var buyOwn = await session.App.SendAsync(HttpMethod.Post, ApiRoutes.ClientPlans, session.Client, new { planId = id });
        Assert.Equal(HttpStatusCode.NotFound, buyOwn.StatusCode);
        await session.App.WithDbAsync(async context => Assert.Empty(await context.ClientPlans.ToListAsync()));
    }

    [Fact]
    public async Task An_own_plan_is_not_a_trainers_plan_in_the_trainer_list()
    {
        await using var session = await StartAsync();
        await CreateIdAsync(session);

        using var response = await session.App.SendAsync(HttpMethod.Get, ApiRoutes.Plans, session.Trainer);

        Assert.Equal(0, (await response.ReadJsonAsync()).GetProperty("totalCount").GetInt32());
    }
}
