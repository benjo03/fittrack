using System.Net;
using System.Text.Json;
using FitTrack.Api.Constants;
using FitTrack.Api.Data;
using FitTrack.Api.Data.Seeding;
using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;
using FitTrack.Api.Services.Auth;
using FitTrack.Api.Services.Messaging;
using FitTrack.Api.Services.Payments;
using FitTrack.Api.Services.Plans;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FitTrack.Api.Tests;

public sealed class TrainerClientTests
{
    private const string Content = "/content";

    private sealed record Session(
        TestApp App,
        string Client,
        string Trainer,
        string Trainer2,
        int ClientId,
        int TrainerId,
        int CatalogPlanId,
        int ClientPlanId) : IAsyncDisposable
    {
        public string ContentRoute => $"{ApiRoutes.ClientPlans}/{ClientPlanId}{Content}";

        public ValueTask DisposeAsync() => App.DisposeAsync();
    }

    // trainer1 sold "Plan snage" (two exercises in one workout) to client1; trainer2 has no clients.
    private static async Task<Session> StartAsync()
    {
        var app = await TestApp.StartAsync();
        await app.WithDbAsync(context => RoleSeeder.SeedAsync(context, CancellationToken.None));
        var client = await app.RegisterAsync("client1");
        var trainer = await app.RegisterAsync("trainer1", "trainer");
        var trainer2 = await app.RegisterAsync("trainer2", "trainer");
        var clientId = await app.UserIdAsync("client1");
        var trainerId = await app.UserIdAsync("trainer1");

        var catalogPlanId = 0;
        var clientPlanId = 0;
        await app.WithDbAsync(async context =>
        {
            foreach (var verification in await context.TrainerVerifications.ToListAsync())
            {
                verification.Status = TrainerVerificationStatus.Verified;
            }

            var plan = await AddPlanAsync(context, trainerId);
            catalogPlanId = plan.Id;
            clientPlanId = await AddPurchaseAsync(context, plan, clientId, ClientPlanStatus.Confirmed);
        });
        return new Session(app, client, trainer, trainer2, clientId, trainerId, catalogPlanId, clientPlanId);
    }

    private static async Task<Plan> AddPlanAsync(FitTrackDbContext context, int trainerId, string name = "Plan snage")
    {
        var muscle = await context.MuscleGroups.FirstOrDefaultAsync() ?? new MuscleGroup { Name = "Prsa" };
        var equipment = await context.EquipmentTypes.FirstOrDefaultAsync() ?? new EquipmentType { Name = "Šipka" };
        var plan = new Plan
        {
            TrainerId = trainerId,
            Name = name,
            SplitType = await context.SplitTypes.FirstOrDefaultAsync() ?? new SplitType { Name = "Full body" },
            DurationWeeks = 2,
            Price = 29.90m,
            IsTemplate = true,
            IsPublished = true,
            CreatedAt = DateTime.UtcNow,
            Workouts =
            [
                new PlanWorkout
                {
                    Name = "Dan A",
                    Order = 1,
                    Exercises = new[] { $"{name} potisak", $"{name} veslanje" }
                        .Select((exercise, index) => new PlanExercise
                        {
                            Exercise = new Exercise { Name = exercise, MuscleGroup = muscle, EquipmentType = equipment },
                            Order = index + 1,
                            Sets = [new PlanExerciseSet { Order = 1, SetType = SetType.Normal, TargetReps = 8 }],
                        })
                        .ToList(),
                },
            ],
        };
        context.Plans.Add(plan);
        await context.SaveChangesAsync();
        return plan;
    }

    // A paid purchase as it is after the trainer accepted it (or in the given status).
    private static async Task<int> AddPurchaseAsync(
        FitTrackDbContext context, Plan plan, int clientId, ClientPlanStatus status)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var clientPlan = new ClientPlan
        {
            ClientId = clientId,
            PlanId = plan.Id,
            PersonalPlan = status == ClientPlanStatus.Pending ? null : PlanCopier.Copy(plan),
            Status = status,
            StartDate = today.AddDays(-2),
            EndDate = today.AddDays(11),
            CreatedAt = DateTime.UtcNow,
        };
        context.Payments.Add(new Payment
        {
            ClientPlan = clientPlan,
            Amount = plan.Price,
            Currency = "bam",
            Status = PaymentStatus.Completed,
            ExternalPaymentId = Guid.NewGuid().ToString("N"),
            CreatedAt = DateTime.UtcNow,
        });
        await context.SaveChangesAsync();
        return clientPlan.Id;
    }

    private static async Task<JsonElement> ReadAsync(Session session, string path, string token)
    {
        using var response = await session.App.SendAsync(HttpMethod.Get, path, token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadJsonAsync();
    }

    private static async Task<HttpStatusCode> StatusAsync(
        Session session, HttpMethod method, string path, string? token, object? body = null)
    {
        using var response = await session.App.SendAsync(method, path, token, body);
        return response.StatusCode;
    }

    private static int Int(JsonElement json, string name) => json.GetProperty(name).GetInt32();

    // The request body of the content as the server returned it, with every id, so it can be edited and sent back.
    private static Dictionary<string, object?> Request(JsonElement content, int reps, bool removeSecond = false, bool newIds = false)
    {
        var workouts = content.GetProperty("workouts").EnumerateArray().Select(workout => new
        {
            id = newIds ? (int?)null : Int(workout, "id"),
            name = workout.GetProperty("name").GetString(),
            exercises = workout.GetProperty("exercises").EnumerateArray()
                .Take(removeSecond ? 1 : int.MaxValue)
                .Select(exercise => new
                {
                    id = newIds ? (int?)null : Int(exercise, "id"),
                    exerciseId = Int(exercise, "exerciseId"),
                    sets = exercise.GetProperty("sets").EnumerateArray().Select(set => new
                    {
                        id = newIds ? (int?)null : Int(set, "id"),
                        setType = set.GetProperty("setType").GetString(),
                        targetReps = reps,
                    }).ToList(),
                }).ToList(),
        }).ToList();
        return new Dictionary<string, object?> { ["workouts"] = workouts };
    }

    private static async Task<int> StartWorkoutAsync(Session session, JsonElement content)
    {
        using var response = await session.App.SendAsync(
            HttpMethod.Post,
            ApiRoutes.Workouts,
            session.Client,
            new { planWorkoutId = Int(content.GetProperty("workouts")[0], "id") });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return Int(await response.ReadJsonAsync(), "id");
    }

    private static async Task<List<int?>> LoggedPlanExerciseIdsAsync(Session session, int workoutId)
    {
        var ids = new List<int?>();
        await session.App.WithDbAsync(async context => ids = await context.WorkoutLogExercises
            .Where(item => item.WorkoutLogId == workoutId)
            .OrderBy(item => item.Order)
            .Select(item => item.PlanExerciseId)
            .ToListAsync());
        return ids;
    }

    [Fact]
    public async Task Only_a_signed_in_trainer_reaches_the_trainer_client_routes()
    {
        await using var session = await StartAsync();
        var client = $"{ApiRoutes.TrainerClients}/{session.ClientId}";
        var routes = new (HttpMethod Method, string Path, object? Body)[]
        {
            (HttpMethod.Get, ApiRoutes.TrainerClients, null),
            (HttpMethod.Get, client, null),
            (HttpMethod.Get, $"{client}/health-logs", null),
            (HttpMethod.Get, session.ContentRoute, null),
            (HttpMethod.Put, session.ContentRoute, new { workouts = Array.Empty<object>() }),
        };

        foreach (var (method, path, body) in routes)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, await StatusAsync(session, method, path, null, body));
            Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(session, method, path, session.Client, body));
        }
    }

    [Fact]
    public async Task The_list_holds_only_the_own_clients_with_a_confirmed_plan()
    {
        await using var session = await StartAsync();
        await session.App.RegisterAsync("client2");
        await session.App.RegisterAsync("client3");
        var client2 = await session.App.UserIdAsync("client2");
        var client3 = await session.App.UserIdAsync("client3");
        await session.App.WithDbAsync(async context =>
        {
            var plan = await context.Plans.Include(item => item.Workouts).ThenInclude(item => item.Exercises).ThenInclude(item => item.Sets)
                .SingleAsync(item => item.Id == session.CatalogPlanId);
            await AddPurchaseAsync(context, plan, client2, ClientPlanStatus.Pending);
            await AddPurchaseAsync(context, plan, client3, ClientPlanStatus.Cancelled);
        });

        var mine = await ReadAsync(session, $"{ApiRoutes.TrainerClients}?pageSize=1000", session.Trainer);
        var others = await ReadAsync(session, ApiRoutes.TrainerClients, session.Trainer2);
        var byPlan = await ReadAsync(session, $"{ApiRoutes.TrainerClients}?search=snage", session.Trainer);
        var none = await ReadAsync(session, $"{ApiRoutes.TrainerClients}?search=nepostojeci", session.Trainer);

        Assert.Equal(1, Int(mine, "totalCount"));
        Assert.Equal(PagingConstants.MaxPageSize, Int(mine, "pageSize"));
        Assert.Equal(session.ClientId, Int(mine.GetProperty("items")[0], "clientId"));
        Assert.Equal(0, Int(others, "totalCount"));
        Assert.Equal(1, Int(byPlan, "totalCount"));
        Assert.Equal(0, Int(none, "totalCount"));
        Assert.Equal(HttpStatusCode.BadRequest, await StatusAsync(
            session, HttpMethod.Get, $"{ApiRoutes.TrainerClients}?search={new string('a', FieldLengths.Name + 1)}", session.Trainer));
        Assert.Equal(HttpStatusCode.NotFound,
            await StatusAsync(session, HttpMethod.Get, $"{ApiRoutes.TrainerClients}/{client2}", session.Trainer));
    }

    [Fact]
    public async Task A_client_carries_plan_progress_weight_trend_and_unread_messages()
    {
        await using var session = await StartAsync();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        await session.App.WithDbAsync(async context =>
        {
            context.HealthLogs.AddRange(
                new HealthLog { UserId = session.ClientId, Date = today.AddDays(-40), WeightKg = 90m, CaloriesKcal = 2000 },
                new HealthLog { UserId = session.ClientId, Date = today.AddDays(-29), WeightKg = 84m, CaloriesKcal = 2000 },
                new HealthLog { UserId = session.ClientId, Date = today.AddDays(-1), WeightKg = 82.5m, CaloriesKcal = 2000 });
            context.WorkoutLogs.AddRange(new[] { WorkoutLogStatus.Completed, WorkoutLogStatus.Discarded }.Select(status => new WorkoutLog
            {
                UserId = session.ClientId,
                ClientPlanId = session.ClientPlanId,
                Name = "Dan A",
                Status = status,
                StartedAt = DateTime.UtcNow.AddHours(-2),
                CreatedAt = DateTime.UtcNow.AddHours(-2),
            }));
            context.Messages.AddRange(
                new Message { ClientPlanId = session.ClientPlanId, SenderId = session.ClientId, Content = "a", SentAt = DateTime.UtcNow },
                new Message { ClientPlanId = session.ClientPlanId, SenderId = session.TrainerId, Content = "b", SentAt = DateTime.UtcNow });
            await context.SaveChangesAsync();
        });

        var client = await ReadAsync(session, $"{ApiRoutes.TrainerClients}/{session.ClientId}", session.Trainer);

        var plan = client.GetProperty("plans")[0];
        Assert.Equal(3, Int(plan, "day"));
        Assert.Equal(14, Int(plan, "totalDays"));
        Assert.Equal(1, Int(plan, "completedWorkoutCount"));
        Assert.Equal(82.5m, client.GetProperty("latestWeightKg").GetDecimal());
        Assert.Equal(-1.5m, client.GetProperty("weightChangeKg").GetDecimal());
        Assert.Equal(1, Int(client, "unreadMessageCount"));
    }

    [Fact]
    public async Task The_health_log_is_readable_only_while_the_client_has_a_confirmed_plan_of_the_trainer()
    {
        await using var session = await StartAsync();
        await session.App.WithDbAsync(async context =>
        {
            context.HealthLogs.Add(new HealthLog
            {
                UserId = session.ClientId,
                Date = DateOnly.FromDateTime(DateTime.UtcNow),
                WeightKg = 80m,
                CaloriesKcal = 2100,
            });
            await context.SaveChangesAsync();
        });
        var route = $"{ApiRoutes.TrainerClients}/{session.ClientId}/health-logs";

        var page = await ReadAsync(session, route, session.Trainer);
        var foreign = await StatusAsync(session, HttpMethod.Get, route, session.Trainer2);
        await session.App.WithDbAsync(async context =>
        {
            (await context.ClientPlans.SingleAsync()).Status = ClientPlanStatus.Cancelled;
            await context.SaveChangesAsync();
        });
        var ended = await StatusAsync(session, HttpMethod.Get, route, session.Trainer);

        Assert.Equal(1, Int(page, "totalCount"));
        Assert.Equal(HttpStatusCode.NotFound, foreign);
        Assert.Equal(HttpStatusCode.NotFound, ended);
    }

    [Fact]
    public async Task An_edit_changes_the_copy_in_place_and_keeps_the_logged_workouts_and_the_catalog_plan()
    {
        await using var session = await StartAsync();
        var before = await ReadAsync(session, session.ContentRoute, session.Trainer);
        var workoutId = await StartWorkoutAsync(session, before);
        var logged = await LoggedPlanExerciseIdsAsync(session, workoutId);

        using var response = await session.App.SendAsync(
            HttpMethod.Put, session.ContentRoute, session.Trainer, Request(before, reps: 12));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var after = await response.ReadJsonAsync();
        Assert.Equal(Ids(before), Ids(after));
        Assert.Equal(2, logged.Count);
        Assert.DoesNotContain(null, logged);
        Assert.Equal(logged, await LoggedPlanExerciseIdsAsync(session, workoutId));
        var targets = await ReadAsync(session, $"{ApiRoutes.Workouts}/active", session.Client);
        Assert.All(
            targets.GetProperty("exercises").EnumerateArray(),
            exercise => Assert.Equal(12, Int(exercise.GetProperty("targets")[0], "targetReps")));
        await session.App.WithDbAsync(async context =>
        {
            var copyId = (await context.ClientPlans.SingleAsync()).PersonalPlanId;
            var exerciseIds = await context.PlanExercises.Where(item => item.PlanWorkout.PlanId == copyId).Select(item => (int?)item.Id).ToListAsync();
            Assert.All(logged, id => Assert.Contains(id, exerciseIds));
            var catalogReps = await context.PlanExerciseSets
                .Where(set => set.PlanExercise.PlanWorkout.PlanId == session.CatalogPlanId)
                .Select(set => set.TargetReps)
                .ToListAsync();
            Assert.Equal([8, 8], catalogReps);
        });
    }

    // Every workout, exercise and set id of a content response, in order.
    private static List<int> Ids(JsonElement content) => content.GetProperty("workouts").EnumerateArray()
        .SelectMany(workout => workout.GetProperty("exercises").EnumerateArray()
            .SelectMany(exercise => exercise.GetProperty("sets").EnumerateArray()
                .Select(set => Int(set, "id"))
                .Prepend(Int(exercise, "id")))
            .Prepend(Int(workout, "id")))
        .ToList();

    [Fact]
    public async Task Removing_a_workout_that_has_logged_trainings_is_refused()
    {
        await using var session = await StartAsync();
        var content = await ReadAsync(session, session.ContentRoute, session.Trainer);
        await StartWorkoutAsync(session, content);

        // New items instead of the old ids would remove the logged workout.
        var status = await StatusAsync(
            session, HttpMethod.Put, session.ContentRoute, session.Trainer, Request(content, reps: 8, newIds: true));

        Assert.Equal(HttpStatusCode.Conflict, status);
    }

    [Fact]
    public async Task Another_trainer_and_an_ended_plan_cannot_be_edited()
    {
        await using var session = await StartAsync();
        var content = await ReadAsync(session, session.ContentRoute, session.Trainer);
        var request = Request(content, reps: 10, removeSecond: true);

        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(session, HttpMethod.Get, session.ContentRoute, session.Trainer2));
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(session, HttpMethod.Put, session.ContentRoute, session.Trainer2, request));
        await session.App.WithDbAsync(async context =>
        {
            (await context.ClientPlans.SingleAsync()).Status = ClientPlanStatus.Completed;
            await context.SaveChangesAsync();
        });
        Assert.Equal(HttpStatusCode.Conflict, await StatusAsync(session, HttpMethod.Get, session.ContentRoute, session.Trainer));
        Assert.Equal(HttpStatusCode.Conflict, await StatusAsync(session, HttpMethod.Put, session.ContentRoute, session.Trainer, request));
    }

    [Fact]
    public async Task The_seeded_purchase_is_added_once_shows_the_client_and_can_be_cancelled()
    {
        var payments = new FakePaymentService { RefundFails = true };
        await using var app = await TestApp.StartAsync(configureServices: services =>
        {
            services.AddSingleton<IPaymentService>(payments);
            services.AddSingleton<IEmailPublisher>(new FakeEmailPublisher());
        });
        await app.WithDbAsync(async context =>
        {
            await RoleSeeder.SeedAsync(context, CancellationToken.None);
            await CatalogSeeder.SeedAsync(context, CancellationToken.None);
            await UserSeeder.SeedAsync(context, new PasswordService(), CancellationToken.None);
            await PlanSeeder.SeedAsync(context, CancellationToken.None);
            await HealthLogSeeder.SeedAsync(context, CancellationToken.None);
            await ClientPlanSeeder.SeedAsync(context, "bam", CancellationToken.None);
            await ClientPlanSeeder.SeedAsync(context, "bam", CancellationToken.None);
        });
        using var trainerLogin = await app.LoginAsync(ClientPlanSeeder.TrainerUsername, SeedAccounts.Password);
        var trainer = (await trainerLogin.ReadJsonAsync()).GetProperty("token").GetString();
        using var clientLogin = await app.LoginAsync(HealthLogSeeder.Username, SeedAccounts.Password);
        var client = (await clientLogin.ReadJsonAsync()).GetProperty("token").GetString();

        using var response = await app.SendAsync(HttpMethod.Get, ApiRoutes.TrainerClients, trainer);
        var clients = (await response.ReadJsonAsync()).GetProperty("items");

        Assert.Equal(1, clients.GetArrayLength());
        Assert.NotEqual(JsonValueKind.Null, clients[0].GetProperty("latestWeightKg").ValueKind);

        var clientPlanId = Int(clients[0].GetProperty("plans")[0], "clientPlanId");
        using var cancel = await app.SendAsync(
            HttpMethod.Post, $"{ApiRoutes.ClientPlans}/{clientPlanId}/cancel", client, new { reason = "Povreda." });

        Assert.Equal(HttpStatusCode.OK, cancel.StatusCode);
        Assert.Empty(payments.Refunds);
        // The cancelled seeded purchase does not come back at the next start.
        await app.WithDbAsync(async context =>
        {
            await ClientPlanSeeder.SeedAsync(context, "bam", CancellationToken.None);
            var clientPlan = await context.ClientPlans.SingleAsync(item => item.Id == clientPlanId);
            Assert.Equal(ClientPlanStatus.Cancelled, clientPlan.Status);
            Assert.Equal(PaymentStatus.Refunded, (await context.Payments.SingleAsync(payment => payment.ExternalPaymentId == ClientPlanSeeder.ExternalPaymentId)).Status);
        });
    }
}
