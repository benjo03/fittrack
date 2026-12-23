using System.Net;
using FitTrack.Api.Constants;
using FitTrack.Api.Data;
using FitTrack.Api.Data.Seeding;
using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;
using FitTrack.Api.Exceptions;
using FitTrack.Api.Services.Messaging;
using FitTrack.Api.Services.Payments;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace FitTrack.Api.Tests;

public sealed class ClientPlanTests
{
    private const decimal Price = 29.90m;
    private const string AdminUsername = "boss";

    private sealed record Session(
        TestApp App,
        FakePaymentService Payments,
        FakeEmailPublisher Emails,
        string Client,
        string Client2,
        string Trainer,
        string Trainer2,
        string Admin,
        int ClientId,
        int PlanId) : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => App.DisposeAsync();
    }

    // With a connection string the API runs on that SQL Server database, which has real transactions.
    private static async Task<Session> StartAsync(string? sqlServer = null)
    {
        var payments = new FakePaymentService();
        var emails = new FakeEmailPublisher();
        var app = await TestApp.StartAsync(configureServices: services =>
        {
            services.AddSingleton<IPaymentService>(payments);
            services.AddSingleton<IEmailPublisher>(emails);
            if (sqlServer is not null)
            {
                services.RemoveAll<DbContextOptions<FitTrackDbContext>>();
                services.RemoveAll<IDbContextOptionsConfiguration<FitTrackDbContext>>();
                services.AddDbContext<FitTrackDbContext>(options => options.UseSqlServer(sqlServer));
            }
        });
        await app.WithDbAsync(context => RoleSeeder.SeedAsync(context, CancellationToken.None));

        var client = await app.RegisterAsync("client1");
        var client2 = await app.RegisterAsync("client2");
        var trainer = await app.RegisterAsync("trainer1", "trainer");
        var trainer2 = await app.RegisterAsync("trainer2", "trainer");
        await app.RegisterAsync(AdminUsername);
        await app.WithDbAsync(async context =>
        {
            var adminRole = await context.Roles.SingleAsync(role => role.Name == AppRoles.Admin);
            (await context.Users.SingleAsync(user => user.Username == AdminUsername)).RoleId = adminRole.Id;
            await context.SaveChangesAsync();
        });
        using var login = await app.LoginAsync(AdminUsername, AuthTestHost.NewPassword);
        var admin = (await login.ReadJsonAsync()).GetProperty("token").GetString()!;

        var planId = 0;
        await app.WithDbAsync(async context => planId = await AddFullPlanAsync(context, "trainer1"));
        return new Session(app, payments, emails, client, client2, trainer, trainer2, admin, await app.UserIdAsync("client1"), planId);
    }

    // A plan with one workout, one exercise and two sets that together use every optional field.
    private static async Task<int> AddFullPlanAsync(FitTrackDbContext context, string trainerUsername)
    {
        var trainerId = await context.Users.Where(user => user.Username == trainerUsername).Select(user => user.Id).SingleAsync();
        var split = await context.SplitTypes.FirstOrDefaultAsync() ?? new SplitType { Name = "Full body" };
        var exercise = await context.Exercises.FirstOrDefaultAsync() ?? await AddExerciseAsync(context);
        var plan = new Plan
        {
            TrainerId = trainerId,
            Name = "Plan snage",
            SplitType = split,
            DurationWeeks = 2,
            Price = Price,
            IsTemplate = true,
            IsPublished = true,
            CreatedAt = DateTime.UtcNow,
            Workouts =
            [
                new PlanWorkout
                {
                    Name = "Dan A",
                    Order = 1,
                    Exercises =
                    [
                        new PlanExercise
                        {
                            Exercise = exercise,
                            Order = 1,
                            Sets =
                            [
                                new PlanExerciseSet { Order = 1, SetType = SetType.WarmUp, TargetReps = 12, TargetRepsMax = null, TargetRir = null, IsUnilateral = false },
                                new PlanExerciseSet { Order = 2, SetType = SetType.Normal, TargetReps = 6, TargetRepsMax = 8, TargetRir = 2, IsUnilateral = true },
                            ],
                        },
                    ],
                },
            ],
        };
        context.Plans.Add(plan);
        await context.SaveChangesAsync();
        return plan.Id;
    }

    private static async Task<Exercise> AddExerciseAsync(FitTrackDbContext context)
    {
        var exercise = new Exercise
        {
            Name = "Potisak",
            MuscleGroup = new MuscleGroup { Name = "Prsa" },
            EquipmentType = new EquipmentType { Name = "Šipka" },
        };
        context.Exercises.Add(exercise);
        await context.SaveChangesAsync();
        return exercise;
    }

    // A purchase paid through the verify endpoint, like the mobile app does.
    private static async Task<int> BuyAsync(Session session, string? token = null, bool pay = true)
    {
        using var purchase = await session.App.SendAsync(
            HttpMethod.Post, ApiRoutes.ClientPlans, token ?? session.Client, new { planId = session.PlanId });
        Assert.Equal(HttpStatusCode.OK, purchase.StatusCode);
        var json = await purchase.ReadJsonAsync();
        var paymentId = json.GetProperty("paymentId").GetInt32();
        if (pay)
        {
            var externalId = "";
            await session.App.WithDbAsync(async context =>
                externalId = (await context.Payments.SingleAsync(payment => payment.Id == paymentId)).ExternalPaymentId!);
            session.Payments.Pay(externalId);
            using var verify = await session.App.SendAsync(HttpMethod.Post, $"{ApiRoutes.Payments}/{paymentId}/verify", token ?? session.Client);
            Assert.Equal(HttpStatusCode.OK, verify.StatusCode);
        }

        return json.GetProperty("clientPlanId").GetInt32();
    }

    private static Task<HttpResponseMessage> ActAsync(Session session, int id, string action, string token, string? reason = null) =>
        session.App.SendAsync(HttpMethod.Post, $"{ApiRoutes.ClientPlans}/{id}/{action}", token, reason is null ? null : new { reason });

    private static async Task<ClientPlan> LoadAsync(Session session, int id)
    {
        ClientPlan? result = null;
        await session.App.WithDbAsync(async context =>
            result = await context.ClientPlans.AsNoTracking().SingleAsync(item => item.Id == id));
        return result!;
    }

    private static async Task<List<ClientPlanStatusChange>> ChangesAsync(Session session, int id)
    {
        var result = new List<ClientPlanStatusChange>();
        await session.App.WithDbAsync(async context =>
            result = await context.ClientPlanStatusChanges.AsNoTracking().Where(item => item.ClientPlanId == id).ToListAsync());
        return result;
    }

    [Fact]
    public async Task Trainer_accepts_a_paid_request_and_the_client_gets_a_full_copy_of_the_plan()
    {
        await using var session = await StartAsync();
        var id = await BuyAsync(session);

        using var response = await ActAsync(session, id, "accept", session.Trainer);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.ReadJsonAsync();
        Assert.Equal(nameof(ClientPlanStatus.Confirmed), json.GetProperty("status").GetString());
        var plan = await LoadAsync(session, id);
        Assert.NotNull(plan.PersonalPlanId);
        Assert.NotNull(plan.ApprovedAt);
        Assert.Equal(DateOnly.FromDateTime(DateTime.UtcNow), plan.StartDate);
        Assert.Equal(plan.StartDate!.Value.AddDays(13), plan.EndDate);

        await session.App.WithDbAsync(async context =>
        {
            var copy = await context.Plans
                .Include(item => item.Workouts).ThenInclude(workout => workout.Exercises).ThenInclude(exercise => exercise.Sets)
                .SingleAsync(item => item.Id == plan.PersonalPlanId);
            Assert.False(copy.IsTemplate);
            Assert.False(copy.IsPublished);
            Assert.Equal(session.PlanId, copy.SourcePlanId);
            var sets = copy.Workouts.Single().Exercises.Single().Sets.OrderBy(set => set.Order).ToList();
            Assert.Equal(SetType.WarmUp, sets[0].SetType);
            Assert.Null(sets[0].TargetRepsMax);
            Assert.False(sets[0].IsUnilateral);
            Assert.Equal(SetType.Normal, sets[1].SetType);
            Assert.Equal(6, sets[1].TargetReps);
            Assert.Equal(8, sets[1].TargetRepsMax);
            Assert.Equal(2, sets[1].TargetRir);
            Assert.True(sets[1].IsUnilateral);

            var original = await context.Plans.Include(item => item.Workouts).SingleAsync(item => item.Id == session.PlanId);
            Assert.Single(original.Workouts);
            Assert.True(original.IsTemplate);
        });
        Assert.Contains(session.Emails.Messages, message => message.Subject == EmailTexts.PlanAcceptedSubject);
        Assert.Single(await ChangesAsync(session, id));
    }

    [Fact]
    public async Task Accept_works_when_the_plan_was_unpublished_and_deleted_after_the_purchase()
    {
        await using var session = await StartAsync();
        var id = await BuyAsync(session);
        await session.App.WithDbAsync(async context =>
        {
            var plan = await context.Plans.SingleAsync(item => item.Id == session.PlanId);
            plan.IsPublished = false;
            plan.IsDeleted = true;
            await context.SaveChangesAsync();
        });

        using var response = await ActAsync(session, id, "accept", session.Trainer);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull((await LoadAsync(session, id)).PersonalPlanId);
    }

    [Fact]
    public async Task An_unpaid_request_cannot_be_accepted_and_is_not_in_the_trainers_list()
    {
        await using var session = await StartAsync();
        var id = await BuyAsync(session, pay: false);

        using var accept = await ActAsync(session, id, "accept", session.Trainer);
        using var list = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.ClientPlans}/requests", session.Trainer);
        using var details = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.ClientPlans}/{id}", session.Trainer);

        Assert.Equal(HttpStatusCode.BadRequest, accept.StatusCode);
        Assert.Contains(ClientPlanMessages.NotPaid, await accept.Content.ReadAsStringAsync());
        Assert.Equal(0, (await list.ReadJsonAsync()).GetProperty("totalCount").GetInt32());
        Assert.Equal(HttpStatusCode.NotFound, details.StatusCode);
        Assert.Equal(ClientPlanStatus.Pending, (await LoadAsync(session, id)).Status);
    }

    [Fact]
    public async Task Reject_of_a_paid_request_refunds_the_charged_amount_and_records_the_reason()
    {
        await using var session = await StartAsync();
        var id = await BuyAsync(session);
        // The plan gets more expensive afterwards: the refund is still what was charged.
        await session.App.WithDbAsync(async context =>
        {
            (await context.Plans.SingleAsync(item => item.Id == session.PlanId)).Price = 99m;
            await context.SaveChangesAsync();
        });

        using var response = await ActAsync(session, id, "reject", session.Trainer, "Trenutno nemam mjesta.");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var refund = Assert.Single(session.Payments.Refunds);
        Assert.Equal(2990, refund.AmountMinor);
        await session.App.WithDbAsync(async context =>
        {
            var plan = await context.ClientPlans.SingleAsync(item => item.Id == id);
            var payment = await context.Payments.SingleAsync(item => item.ClientPlanId == id);
            Assert.Equal(ClientPlanStatus.Cancelled, plan.Status);
            Assert.Equal("Trenutno nemam mjesta.", plan.CancellationReason);
            Assert.Equal(PaymentStatus.Refunded, payment.Status);
            Assert.Equal(Price, payment.RefundedAmount);
            Assert.StartsWith("re_fake_", payment.ExternalRefundId);
            Assert.NotNull(payment.RefundedAt);
        });
        var change = Assert.Single(await ChangesAsync(session, id));
        Assert.Equal("Trenutno nemam mjesta.", change.Reason);
        Assert.Contains(
            session.Emails.Messages,
            message => message.Subject == EmailTexts.PlanRejectedSubject && message.Body.Contains("Trenutno nemam mjesta."));
    }

    [Theory]
    [InlineData("client")]
    [InlineData("trainer")]
    [InlineData("admin")]
    public async Task Cancel_of_a_confirmed_plan_refunds_in_full_for_client_trainer_and_admin(string actor)
    {
        await using var session = await StartAsync();
        var id = await BuyAsync(session);
        using var accept = await ActAsync(session, id, "accept", session.Trainer);
        Assert.Equal(HttpStatusCode.OK, accept.StatusCode);
        var token = actor switch { "client" => session.Client, "trainer" => session.Trainer, _ => session.Admin };

        using var response = await ActAsync(session, id, "cancel", token, "Povreda.");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var refund = Assert.Single(session.Payments.Refunds);
        Assert.StartsWith("pi_", refund.ExternalId);
        Assert.Equal(2990, refund.AmountMinor);
        Assert.Equal(PaymentStatus.Refunded, await PaymentStatusAsync(session));
        Assert.Equal(ClientPlanStatus.Cancelled, (await LoadAsync(session, id)).Status);
        Assert.Equal(2, (await ChangesAsync(session, id)).Count);
    }

    [Theory]
    [InlineData("client")]
    [InlineData("trainer")]
    [InlineData("admin")]
    public async Task Cancel_of_a_seeded_payment_records_the_full_refund_without_calling_the_provider(string actor)
    {
        await using var session = await StartAsync();
        var id = await BuyAsync(session);
        using var accept = await ActAsync(session, id, "accept", session.Trainer);
        Assert.Equal(HttpStatusCode.OK, accept.StatusCode);
        await session.App.WithDbAsync(async context =>
        {
            (await context.Payments.SingleAsync()).ExternalPaymentId = $"{PaymentConstants.SeedReferencePrefix}client_plan";
            await context.SaveChangesAsync();
        });
        // A call to the provider would fail the cancel.
        session.Payments.RefundFails = true;
        var token = actor switch { "client" => session.Client, "trainer" => session.Trainer, _ => session.Admin };

        using var response = await ActAsync(session, id, "cancel", token, "Povreda.");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty(session.Payments.Refunds);
        Assert.Equal(ClientPlanStatus.Cancelled, (await LoadAsync(session, id)).Status);
        await session.App.WithDbAsync(async context =>
        {
            var payment = await context.Payments.SingleAsync();
            Assert.Equal(PaymentStatus.Refunded, payment.Status);
            Assert.Equal(Price, payment.RefundedAmount);
            Assert.StartsWith(PaymentConstants.SeedReferencePrefix, payment.ExternalRefundId);
            Assert.NotNull(payment.RefundedAt);
        });
    }

    [Fact]
    public async Task Cancel_of_an_unpaid_request_cancels_the_intent_without_a_refund()
    {
        await using var session = await StartAsync();
        var id = await BuyAsync(session, pay: false);

        using var response = await ActAsync(session, id, "cancel", session.Client, "Predomislio sam se.");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty(session.Payments.Refunds);
        Assert.Equal(1, session.Payments.CancelCalls);
        await session.App.WithDbAsync(async context =>
        {
            Assert.Equal(PaymentStatus.Failed, (await context.Payments.SingleAsync()).Status);
            Assert.Equal(ClientPlanStatus.Cancelled, (await context.ClientPlans.SingleAsync()).Status);
        });
        Assert.DoesNotContain(session.Emails.Messages, message => message.Body.Contains("Vraćen vam je"));
    }

    [Fact]
    public async Task Cancel_of_an_unpaid_request_works_when_the_intent_was_already_cancelled_by_a_failed_attempt()
    {
        await using var session = await StartAsync();
        var id = await BuyAsync(session, pay: false);
        var externalId = "";
        await session.App.WithDbAsync(async context => externalId = (await context.Payments.SingleAsync()).ExternalPaymentId!);
        await session.Payments.CancelIntentAsync(externalId, CancellationToken.None);

        using var response = await ActAsync(session, id, "cancel", session.Client, "Ponovo.");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(PaymentStatus.Failed, await PaymentStatusAsync(session));
        Assert.Equal(ClientPlanStatus.Cancelled, (await LoadAsync(session, id)).Status);
    }

    [Fact]
    public async Task Cancel_twice_refunds_once_and_the_second_call_is_refused()
    {
        await using var session = await StartAsync();
        var id = await BuyAsync(session);

        using var first = await ActAsync(session, id, "cancel", session.Client, "Prvi put.");
        using var second = await ActAsync(session, id, "cancel", session.Client, "Drugi put.");

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, second.StatusCode);
        Assert.Single(session.Payments.Refunds);
        Assert.Single(await ChangesAsync(session, id));
    }

    [Fact]
    public async Task Accept_and_cancel_at_the_same_time_end_in_one_consistent_state()
    {
        await using var session = await StartAsync();
        var id = await BuyAsync(session);

        var responses = await Task.WhenAll(
            ActAsync(session, id, "accept", session.Trainer),
            ActAsync(session, id, "cancel", session.Client, "Istovremeno."));

        Assert.All(
            responses,
            response => Assert.True(response.StatusCode is HttpStatusCode.OK or HttpStatusCode.BadRequest or HttpStatusCode.Conflict));
        var plan = await LoadAsync(session, id);
        Assert.True(plan.Status is ClientPlanStatus.Confirmed or ClientPlanStatus.Cancelled);
        Assert.Equal(plan.Status == ClientPlanStatus.Cancelled ? 1 : 0, session.Payments.Refunds.Count);
    }

    [Fact]
    public async Task A_stale_status_makes_the_save_fail_with_a_concurrency_error()
    {
        await using var session = await StartAsync();
        var id = await BuyAsync(session);

        await using var first = session.App.Services.CreateAsyncScope();
        await using var second = session.App.Services.CreateAsyncScope();
        var firstContext = first.ServiceProvider.GetRequiredService<FitTrackDbContext>();
        var secondContext = second.ServiceProvider.GetRequiredService<FitTrackDbContext>();
        var seenByFirst = await firstContext.ClientPlans.Include(item => item.Plan).SingleAsync(item => item.Id == id);
        var seenBySecond = await secondContext.ClientPlans.Include(item => item.Plan).SingleAsync(item => item.Id == id);

        new ClientPlanStateMachine(firstContext).Apply(
            seenByFirst, ClientPlanStatus.Confirmed, new ClientPlanActor(seenByFirst.Plan.TrainerId!.Value, AppRoles.Trainer), null);
        await firstContext.SaveChangesAsync();
        new ClientPlanStateMachine(secondContext).Apply(
            seenBySecond, ClientPlanStatus.Cancelled, new ClientPlanActor(session.ClientId, AppRoles.Client), "Kasno.");

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => secondContext.SaveChangesAsync());
    }

    [Fact]
    public async Task A_failed_refund_keeps_the_purchase_as_it_was()
    {
        await using var session = await StartAsync();
        var id = await BuyAsync(session);
        session.Payments.RefundFails = true;
        await session.App.WithDbAsync(async context =>
            Assert.StartsWith("pi_", (await context.Payments.SingleAsync()).ExternalPaymentId));

        using var response = await ActAsync(session, id, "cancel", session.Client, "Pokušaj.");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(PaymentStatus.Completed, await PaymentStatusAsync(session));
    }

    [SqlServerFact]
    public async Task A_failed_refund_of_a_normal_payment_rolls_the_cancel_back()
    {
        var connection = new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable(SqlServerFactAttribute.Variable)!)
        {
            InitialCatalog = $"fittrack_verify_{Guid.NewGuid():N}",
        }.ConnectionString;
        await using var database = new FitTrackDbContext(
            new DbContextOptionsBuilder<FitTrackDbContext>().UseSqlServer(connection).Options);
        try
        {
            await database.Database.MigrateAsync();
            await using var session = await StartAsync(connection);
            var id = await BuyAsync(session);
            using var accept = await ActAsync(session, id, "accept", session.Trainer);
            Assert.Equal(HttpStatusCode.OK, accept.StatusCode);
            session.Payments.RefundFails = true;

            using var response = await ActAsync(session, id, "cancel", session.Client, "Pokušaj.");

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.StartsWith("pi_", (await database.Payments.AsNoTracking().SingleAsync()).ExternalPaymentId);
            Assert.Equal(PaymentStatus.Completed, await PaymentStatusAsync(session));
            Assert.Equal(ClientPlanStatus.Confirmed, (await LoadAsync(session, id)).Status);
            Assert.Single(await ChangesAsync(session, id));
        }
        finally
        {
            await database.Database.EnsureDeletedAsync();
        }
    }

    [Fact]
    public async Task Cancel_that_lost_its_answer_after_the_refund_is_repaired_by_a_repeated_cancel_with_the_same_refund()
    {
        await using var session = await StartAsync();
        var id = await BuyAsync(session);
        var externalId = "";
        var paymentId = 0;
        await session.App.WithDbAsync(async context =>
        {
            var payment = await context.Payments.SingleAsync();
            externalId = payment.ExternalPaymentId!;
            paymentId = payment.Id;
        });
        // The provider made the refund, but the answer was lost and nothing was saved.
        var lost = await session.Payments.RefundAsync(
            externalId, 2990, $"{PaymentConstants.RefundKeyPrefix}{paymentId}-{externalId}", CancellationToken.None);

        using var response = await ActAsync(session, id, "cancel", session.Client, "Ponovo.");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await session.App.WithDbAsync(async context =>
        {
            var payment = await context.Payments.SingleAsync();
            Assert.Equal(lost.Id, payment.ExternalRefundId);
            Assert.Equal(PaymentStatus.Refunded, payment.Status);
            Assert.Equal(Price, payment.RefundedAmount);
        });
        Assert.Equal(2, session.Payments.Refunds.Count);
        Assert.Equal(session.Payments.Refunds[0].Key, session.Payments.Refunds[1].Key);
    }

    [Fact]
    public async Task Forbidden_transitions_return_400_with_a_clear_message()
    {
        await using var session = await StartAsync();
        var id = await BuyAsync(session);
        using var cancel = await ActAsync(session, id, "cancel", session.Client, "Odustajem.");
        Assert.Equal(HttpStatusCode.OK, cancel.StatusCode);

        using var accept = await ActAsync(session, id, "accept", session.Trainer);
        using var complete = await ActAsync(session, id, "complete", session.Client);
        using var reject = await ActAsync(session, id, "reject", session.Trainer, "Kasno.");

        Assert.Equal(HttpStatusCode.BadRequest, accept.StatusCode);
        Assert.Contains("„otkazan“", await accept.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.BadRequest, complete.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, reject.StatusCode);
        Assert.Single(session.Payments.Refunds);
    }

    [Fact]
    public async Task Reason_is_required_and_limited_for_reject_and_cancel()
    {
        await using var session = await StartAsync();
        var id = await BuyAsync(session);

        using var empty = await ActAsync(session, id, "cancel", session.Client, "   ");
        using var tooLong = await ActAsync(session, id, "reject", session.Trainer, new string('a', FieldLengths.Reason + 1));
        using var missing = await session.App.SendAsync(HttpMethod.Post, $"{ApiRoutes.ClientPlans}/{id}/cancel", session.Client, new { });

        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        Assert.Contains(ClientPlanMessages.ReasonLength, await tooLong.Content.ReadAsStringAsync());
        Assert.Contains(ClientPlanMessages.ReasonRequired, await missing.Content.ReadAsStringAsync());
        Assert.Empty(session.Payments.Refunds);
        Assert.Equal(PaymentStatus.Completed, await PaymentStatusAsync(session));
    }

    [Fact]
    public async Task Only_the_owners_and_the_right_roles_may_act()
    {
        await using var session = await StartAsync();
        var id = await BuyAsync(session);

        using var otherClient = await ActAsync(session, id, "cancel", session.Client2, "Tuđe.");
        using var otherTrainer = await ActAsync(session, id, "accept", session.Trainer2);
        using var clientAccepts = await ActAsync(session, id, "accept", session.Client);
        using var adminAccepts = await ActAsync(session, id, "accept", session.Admin);
        using var adminCompletes = await ActAsync(session, id, "complete", session.Admin);
        using var noToken = await session.App.Client.PostAsync($"{ApiRoutes.ClientPlans}/{id}/cancel", null);

        Assert.Equal(HttpStatusCode.NotFound, otherClient.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, otherTrainer.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, clientAccepts.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, adminAccepts.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, adminCompletes.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, noToken.StatusCode);
        Assert.Equal(ClientPlanStatus.Pending, (await LoadAsync(session, id)).Status);
    }

    [Fact]
    public async Task Complete_only_after_the_end_date_by_the_client_or_the_trainer()
    {
        await using var session = await StartAsync();
        var id = await BuyAsync(session);
        using var accept = await ActAsync(session, id, "accept", session.Trainer);
        Assert.Equal(HttpStatusCode.OK, accept.StatusCode);

        using var early = await ActAsync(session, id, "complete", session.Client);
        Assert.Equal(HttpStatusCode.BadRequest, early.StatusCode);
        Assert.Contains("Plan se može završiti tek nakon", await early.Content.ReadAsStringAsync());
        Assert.Equal(ClientPlanStatus.Confirmed, (await LoadAsync(session, id)).Status);

        await session.App.WithDbAsync(async context =>
        {
            var plan = await context.ClientPlans.SingleAsync();
            plan.StartDate = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-20);
            plan.EndDate = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1);
            await context.SaveChangesAsync();
        });
        using var done = await ActAsync(session, id, "complete", session.Trainer);

        Assert.Equal(HttpStatusCode.OK, done.StatusCode);
        var completed = await LoadAsync(session, id);
        Assert.Equal(ClientPlanStatus.Completed, completed.Status);
        Assert.NotNull(completed.CompletedAt);
        using var cancelCompleted = await ActAsync(session, id, "cancel", session.Client, "Kasno.");
        Assert.Equal(HttpStatusCode.BadRequest, cancelCompleted.StatusCode);
        Assert.Empty(session.Payments.Refunds);
    }

    [Fact]
    public async Task Lists_are_scoped_filtered_searched_and_paged()
    {
        await using var session = await StartAsync();
        var first = await BuyAsync(session);
        await BuyAsync(session, session.Client2);
        using var accept = await ActAsync(session, first, "accept", session.Trainer);
        Assert.Equal(HttpStatusCode.OK, accept.StatusCode);

        using var mine = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.ClientPlans}/mine", session.Client);
        using var pending = await session.App.SendAsync(
            HttpMethod.Get, $"{ApiRoutes.ClientPlans}/requests?status={ClientPlanStatus.Pending}", session.Trainer);
        using var otherTrainer = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.ClientPlans}/requests", session.Trainer2);
        using var adminSearch = await session.App.SendAsync(
            HttpMethod.Get, $"{ApiRoutes.ClientPlans}?search=Plan&pageSize=1000", session.Admin);
        using var adminNoMatch = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.ClientPlans}?search=nijepronadjen", session.Admin);
        using var clientOnAdminList = await session.App.SendAsync(HttpMethod.Get, ApiRoutes.ClientPlans, session.Client);
        using var trainerOnMine = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.ClientPlans}/mine", session.Trainer);

        Assert.Equal(1, (await mine.ReadJsonAsync()).GetProperty("totalCount").GetInt32());
        Assert.Equal(1, (await pending.ReadJsonAsync()).GetProperty("totalCount").GetInt32());
        Assert.Equal(0, (await otherTrainer.ReadJsonAsync()).GetProperty("totalCount").GetInt32());
        var adminJson = await adminSearch.ReadJsonAsync();
        Assert.Equal(2, adminJson.GetProperty("totalCount").GetInt32());
        Assert.Equal(PagingConstants.MaxPageSize, adminJson.GetProperty("pageSize").GetInt32());
        Assert.Equal(0, (await adminNoMatch.ReadJsonAsync()).GetProperty("totalCount").GetInt32());
        Assert.Equal(HttpStatusCode.Forbidden, clientOnAdminList.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, trainerOnMine.StatusCode);
    }

    [Fact]
    public async Task Details_show_the_history_with_who_when_and_why()
    {
        await using var session = await StartAsync();
        var id = await BuyAsync(session);
        using var accept = await ActAsync(session, id, "accept", session.Trainer);
        using var cancel = await ActAsync(session, id, "cancel", session.Admin, "Zahtjev klijenta.");
        Assert.Equal(HttpStatusCode.OK, cancel.StatusCode);

        using var details = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.ClientPlans}/{id}", session.Client);

        var json = await details.ReadJsonAsync();
        var history = json.GetProperty("history");
        Assert.Equal(2, history.GetArrayLength());
        Assert.Equal(AppRoles.Trainer, history[0].GetProperty("changedByRole").GetString());
        Assert.Equal(AppRoles.Admin, history[1].GetProperty("changedByRole").GetString());
        Assert.Equal("Zahtjev klijenta.", history[1].GetProperty("reason").GetString());
        Assert.Equal(Price, json.GetProperty("refundedAmount").GetDecimal());
    }

    [Fact]
    public async Task Details_list_the_workouts_of_the_copy_only_for_the_owning_client_while_confirmed()
    {
        await using var session = await StartAsync();
        var id = await BuyAsync(session);
        var path = $"{ApiRoutes.ClientPlans}/{id}";

        using var pendingForClient = await session.App.SendAsync(HttpMethod.Get, path, session.Client);
        using var accept = await ActAsync(session, id, "accept", session.Trainer);
        using var confirmedForClient = await session.App.SendAsync(HttpMethod.Get, path, session.Client);
        using var confirmedForTrainer = await session.App.SendAsync(HttpMethod.Get, path, session.Trainer);
        using var confirmedForAdmin = await session.App.SendAsync(HttpMethod.Get, path, session.Admin);
        using var confirmedForOtherClient = await session.App.SendAsync(HttpMethod.Get, path, session.Client2);
        using var cancel = await ActAsync(session, id, "cancel", session.Client, "Predomislio sam se.");
        using var cancelledForClient = await session.App.SendAsync(HttpMethod.Get, path, session.Client);

        Assert.Equal(0, (await pendingForClient.ReadJsonAsync()).GetProperty("workouts").GetArrayLength());
        var workouts = (await confirmedForClient.ReadJsonAsync()).GetProperty("workouts");
        Assert.True(workouts.GetArrayLength() > 0);
        Assert.False(string.IsNullOrWhiteSpace(workouts[0].GetProperty("name").GetString()));
        Assert.True(workouts[0].GetProperty("exerciseCount").GetInt32() > 0);
        Assert.Equal(0, (await confirmedForTrainer.ReadJsonAsync()).GetProperty("workouts").GetArrayLength());
        Assert.Equal(0, (await confirmedForAdmin.ReadJsonAsync()).GetProperty("workouts").GetArrayLength());
        Assert.Equal(HttpStatusCode.NotFound, confirmedForOtherClient.StatusCode);
        Assert.Equal(0, (await cancelledForClient.ReadJsonAsync()).GetProperty("workouts").GetArrayLength());
    }

    [Fact]
    public async Task A_workout_of_the_copy_listed_in_the_details_can_be_started()
    {
        await using var session = await StartAsync();
        var id = await BuyAsync(session);
        using var accept = await ActAsync(session, id, "accept", session.Trainer);
        using var details = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.ClientPlans}/{id}", session.Client);
        var workoutId = (await details.ReadJsonAsync()).GetProperty("workouts")[0].GetProperty("id").GetInt32();

        using var start = await session.App.SendAsync(
            HttpMethod.Post, ApiRoutes.Workouts, session.Client, new { planWorkoutId = workoutId });

        Assert.Equal(HttpStatusCode.Created, start.StatusCode);
        Assert.Equal(id, (await start.ReadJsonAsync()).GetProperty("clientPlanId").GetInt32());
    }

    [Fact]
    public async Task A_publish_failure_of_the_e_mail_does_not_undo_the_change()
    {
        await using var session = await StartAsync();
        var id = await BuyAsync(session);
        session.Emails.Fails = true;

        using var response = await ActAsync(session, id, "accept", session.Trainer);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(ClientPlanStatus.Confirmed, (await LoadAsync(session, id)).Status);
    }

    [Fact]
    public void The_refund_calculator_returns_the_charged_amount_that_is_not_refunded_yet()
    {
        var payment = new Payment { Amount = 29.90m, RefundedAmount = 0m };

        Assert.Equal(29.90m, RefundCalculator.Calculate(payment, ClientPlanStatus.Pending, DateTime.UtcNow));
        Assert.Equal(29.90m, RefundCalculator.Calculate(payment, ClientPlanStatus.Confirmed, DateTime.UtcNow));
        payment.RefundedAmount = 10m;
        Assert.Equal(19.90m, RefundCalculator.Calculate(payment, ClientPlanStatus.Confirmed, DateTime.UtcNow));
    }

    [Theory]
    [InlineData(ClientPlanStatus.Pending, ClientPlanStatus.Confirmed, AppRoles.Trainer, true)]
    [InlineData(ClientPlanStatus.Pending, ClientPlanStatus.Confirmed, AppRoles.Client, false)]
    [InlineData(ClientPlanStatus.Pending, ClientPlanStatus.Confirmed, AppRoles.Admin, false)]
    [InlineData(ClientPlanStatus.Pending, ClientPlanStatus.Cancelled, AppRoles.Trainer, true)]
    [InlineData(ClientPlanStatus.Pending, ClientPlanStatus.Cancelled, AppRoles.Client, true)]
    [InlineData(ClientPlanStatus.Pending, ClientPlanStatus.Cancelled, AppRoles.Admin, true)]
    [InlineData(ClientPlanStatus.Pending, ClientPlanStatus.Completed, AppRoles.Client, null)]
    [InlineData(ClientPlanStatus.Confirmed, ClientPlanStatus.Cancelled, AppRoles.Trainer, true)]
    [InlineData(ClientPlanStatus.Confirmed, ClientPlanStatus.Cancelled, AppRoles.Client, true)]
    [InlineData(ClientPlanStatus.Confirmed, ClientPlanStatus.Cancelled, AppRoles.Admin, true)]
    [InlineData(ClientPlanStatus.Confirmed, ClientPlanStatus.Completed, AppRoles.Trainer, true)]
    [InlineData(ClientPlanStatus.Confirmed, ClientPlanStatus.Completed, AppRoles.Client, true)]
    [InlineData(ClientPlanStatus.Confirmed, ClientPlanStatus.Completed, AppRoles.Admin, false)]
    [InlineData(ClientPlanStatus.Confirmed, ClientPlanStatus.Pending, AppRoles.Admin, null)]
    [InlineData(ClientPlanStatus.Cancelled, ClientPlanStatus.Confirmed, AppRoles.Trainer, null)]
    [InlineData(ClientPlanStatus.Cancelled, ClientPlanStatus.Cancelled, AppRoles.Admin, null)]
    [InlineData(ClientPlanStatus.Completed, ClientPlanStatus.Cancelled, AppRoles.Admin, null)]
    [InlineData(ClientPlanStatus.Completed, ClientPlanStatus.Confirmed, AppRoles.Trainer, null)]
    public async Task The_transition_table_allows_exactly_the_planned_changes(
        ClientPlanStatus from,
        ClientPlanStatus to,
        string role,
        bool? allowed)
    {
        await using var session = await StartAsync();
        await session.App.WithDbAsync(async context =>
        {
            var trainerId = await context.Users.Where(user => user.Username == "trainer1").Select(user => user.Id).SingleAsync();
            var userId = role switch
            {
                AppRoles.Trainer => trainerId,
                AppRoles.Client => session.ClientId,
                _ => await context.Users.Where(user => user.Username == AdminUsername).Select(user => user.Id).SingleAsync(),
            };
            var plan = new ClientPlan
            {
                ClientId = session.ClientId,
                PlanId = session.PlanId,
                Plan = await context.Plans.SingleAsync(item => item.Id == session.PlanId),
                Status = from,
                CreatedAt = DateTime.UtcNow,
            };
            var machine = new ClientPlanStateMachine(context);
            var actor = new ClientPlanActor(userId, role);

            switch (allowed)
            {
                case true:
                    machine.Apply(plan, to, actor, "Razlog.");
                    Assert.Equal(to, plan.Status);
                    break;
                case false:
                    Assert.Throws<ForbiddenException>(() => machine.Apply(plan, to, actor, "Razlog."));
                    Assert.Equal(from, plan.Status);
                    break;
                default:
                    Assert.Throws<BusinessException>(() => machine.Apply(plan, to, actor, "Razlog."));
                    Assert.Equal(from, plan.Status);
                    break;
            }
        });
    }

    private static async Task<PaymentStatus> PaymentStatusAsync(Session session)
    {
        var status = PaymentStatus.Pending;
        await session.App.WithDbAsync(async context => status = (await context.Payments.SingleAsync()).Status);
        return status;
    }
}
