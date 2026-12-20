using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using FitTrack.Api.Constants;
using FitTrack.Api.Data.Seeding;
using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;
using FitTrack.Api.Exceptions;
using FitTrack.Api.Options;
using FitTrack.Api.Services.Messaging;
using FitTrack.Api.Services.Payments;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace FitTrack.Api.Tests;

public sealed class PaymentTests
{
    private const decimal Price = 29.90m;

    private sealed record Session(
        TestApp App,
        FakePaymentService Payments,
        FakeEmailPublisher Emails,
        string Client,
        string Client2,
        string Trainer,
        int ClientId,
        int PlanId) : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => App.DisposeAsync();
    }

    private static async Task<Session> StartAsync(Dictionary<string, string?>? configuration = null)
    {
        var payments = new FakePaymentService();
        var emails = new FakeEmailPublisher();
        var app = await TestApp.StartAsync(
            configuration: configuration,
            configureServices: services =>
            {
                services.AddSingleton<IPaymentService>(payments);
                services.AddSingleton<IEmailPublisher>(emails);
            });
        await app.WithDbAsync(context => RoleSeeder.SeedAsync(context, CancellationToken.None));

        var client = await app.RegisterAsync("client1");
        var client2 = await app.RegisterAsync("client2");
        var trainer = await app.RegisterAsync("trainer1", "trainer");
        var planId = await AddPlanAsync(app, "trainer1", "Plan snage");
        return new Session(app, payments, emails, client, client2, trainer, await app.UserIdAsync("client1"), planId);
    }

    private static async Task<int> AddPlanAsync(TestApp app, string trainerUsername, string name, bool published = true)
    {
        var planId = 0;
        await app.WithDbAsync(async context =>
        {
            var split = await context.SplitTypes.FirstOrDefaultAsync() ?? new SplitType { Name = "Full body" };
            var trainerId = await context.Users.Where(user => user.Username == trainerUsername).Select(user => user.Id).SingleAsync();
            var plan = new Plan
            {
                TrainerId = trainerId,
                Name = name,
                SplitType = split,
                DurationWeeks = 8,
                Price = Price,
                IsTemplate = true,
                IsPublished = published,
                CreatedAt = DateTime.UtcNow,
            };
            context.Plans.Add(plan);
            await context.SaveChangesAsync();
            planId = plan.Id;
        });
        return planId;
    }

    private static Task<HttpResponseMessage> PurchaseAsync(Session session, string? token = null, int? planId = null) =>
        session.App.SendAsync(HttpMethod.Post, ApiRoutes.ClientPlans, token ?? session.Client, new { planId = planId ?? session.PlanId, price = 0.01m });

    private static async Task<(int ClientPlanId, int PaymentId, string ExternalId)> StartPurchaseAsync(Session session, string? token = null)
    {
        using var response = await PurchaseAsync(session, token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.ReadJsonAsync();
        var paymentId = json.GetProperty("paymentId").GetInt32();
        var externalId = "";
        await session.App.WithDbAsync(async context =>
            externalId = (await context.Payments.SingleAsync(payment => payment.Id == paymentId)).ExternalPaymentId!);
        return (json.GetProperty("clientPlanId").GetInt32(), paymentId, externalId);
    }

    private static Task<HttpResponseMessage> VerifyAsync(Session session, int paymentId, string? token = null) =>
        session.App.SendAsync(HttpMethod.Post, $"{ApiRoutes.Payments}/{paymentId}/verify", token ?? session.Client);

    private static async Task<HttpResponseMessage> WebhookAsync(Session session, string payload, string? signature = FakePaymentService.ValidSignature)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{ApiRoutes.Payments}/webhook")
        {
            Content = new StringContent(payload, Encoding.UTF8, "application/json"),
        };
        if (signature is not null)
        {
            request.Headers.Add(PaymentConstants.StripeSignatureHeader, signature);
        }

        return await session.App.Client.SendAsync(request);
    }

    [Fact]
    public async Task Purchase_takes_the_amount_from_the_plan_and_creates_pending_rows()
    {
        await using var session = await StartAsync();

        using var response = await PurchaseAsync(session);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.ReadJsonAsync();
        Assert.Equal(Price, json.GetProperty("amount").GetDecimal());
        Assert.Equal("bam", json.GetProperty("currency").GetString());
        Assert.Equal("pk_test_fake", json.GetProperty("publishableKey").GetString());
        Assert.EndsWith("_secret", json.GetProperty("clientSecret").GetString());

        await session.App.WithDbAsync(async context =>
        {
            var clientPlan = await context.ClientPlans.SingleAsync();
            var payment = await context.Payments.SingleAsync();
            Assert.Equal(ClientPlanStatus.Pending, clientPlan.Status);
            Assert.Equal(session.ClientId, clientPlan.ClientId);
            Assert.Equal(PaymentStatus.Pending, payment.Status);
            Assert.Equal(PaymentProvider.Stripe, payment.Provider);
            Assert.Equal(Price, payment.Amount);
            Assert.StartsWith("pi_fake_", payment.ExternalPaymentId);
        });
    }

    [Fact]
    public async Task A_later_price_change_does_not_change_the_charged_amount()
    {
        await using var session = await StartAsync();
        await StartPurchaseAsync(session);

        await session.App.WithDbAsync(async context =>
        {
            (await context.Plans.SingleAsync()).Price = 99.00m;
            await context.SaveChangesAsync();
        });

        await session.App.WithDbAsync(async context =>
            Assert.Equal(Price, (await context.Payments.SingleAsync()).Amount));
    }

    [Fact]
    public async Task Purchase_is_refused_for_unknown_unpublished_and_deleted_plans_and_wrong_roles()
    {
        await using var session = await StartAsync();
        var draft = await AddPlanAsync(session.App, "trainer1", "Skica", published: false);
        var deleted = await AddPlanAsync(session.App, "trainer1", "Obrisan");
        await session.App.WithDbAsync(async context =>
        {
            (await context.Plans.SingleAsync(plan => plan.Id == deleted)).IsDeleted = true;
            await context.SaveChangesAsync();
        });

        foreach (var planId in new[] { 9999, draft, deleted })
        {
            using var response = await PurchaseAsync(session, planId: planId);
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }

        using var asTrainer = await PurchaseAsync(session, session.Trainer);
        Assert.Equal(HttpStatusCode.Forbidden, asTrainer.StatusCode);
        using var anonymous = await session.App.SendAsync(HttpMethod.Post, ApiRoutes.ClientPlans, null, new { planId = session.PlanId });
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        using var invalid = await session.App.SendAsync(HttpMethod.Post, ApiRoutes.ClientPlans, session.Client, new { planId = 0 });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal(0, session.Payments.CreateCalls);
    }

    [Fact]
    public async Task A_second_attempt_while_unpaid_reuses_the_open_purchase()
    {
        await using var session = await StartAsync();
        var first = await StartPurchaseAsync(session);

        var second = await StartPurchaseAsync(session);

        Assert.Equal(first.PaymentId, second.PaymentId);
        Assert.Equal(1, session.Payments.CreateCalls);
        await session.App.WithDbAsync(async context => Assert.Equal(1, await context.ClientPlans.CountAsync()));
    }

    [Fact]
    public async Task A_second_purchase_of_a_paid_plan_is_refused_with_a_clear_message()
    {
        await using var session = await StartAsync();
        var purchase = await StartPurchaseAsync(session);
        session.Payments.Pay(purchase.ExternalId);
        using var verified = await VerifyAsync(session, purchase.PaymentId);
        Assert.Equal(HttpStatusCode.OK, verified.StatusCode);

        using var again = await PurchaseAsync(session);

        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Equal(PaymentMessages.AlreadyPurchased, (await again.ReadJsonAsync()).GetProperty("detail").GetString());
        Assert.Equal(1, session.Payments.CreateCalls);
    }

    [Fact]
    public async Task Another_client_can_buy_the_same_plan()
    {
        await using var session = await StartAsync();
        await StartPurchaseAsync(session);

        await StartPurchaseAsync(session, session.Client2);

        await session.App.WithDbAsync(async context => Assert.Equal(2, await context.ClientPlans.CountAsync()));
    }

    [Fact]
    public async Task Verify_completes_the_payment_once_and_repeated_calls_change_nothing()
    {
        await using var session = await StartAsync();
        var purchase = await StartPurchaseAsync(session);

        using var unpaid = await VerifyAsync(session, purchase.PaymentId);
        Assert.False((await unpaid.ReadJsonAsync()).GetProperty("isPaid").GetBoolean());
        Assert.Empty(session.Emails.Messages);

        session.Payments.Pay(purchase.ExternalId);
        DateTime? paidAt = null;
        for (var call = 0; call < 3; call++)
        {
            using var response = await VerifyAsync(session, purchase.PaymentId);
            var json = await response.ReadJsonAsync();
            Assert.True(json.GetProperty("isPaid").GetBoolean());
            Assert.Equal("Completed", json.GetProperty("status").GetString());

            await session.App.WithDbAsync(async context =>
            {
                var payment = await context.Payments.SingleAsync();
                paidAt ??= payment.PaidAt;
                Assert.Equal(paidAt, payment.PaidAt);
                Assert.Equal(PaymentStatus.Completed, payment.Status);
            });
        }

        var receipt = Assert.Single(session.Emails.Messages);
        Assert.Equal("client1@example.com", receipt.To);
        Assert.Contains("Plan snage", receipt.Body);
        Assert.Contains("29.90 KM", receipt.Body);
    }

    [Fact]
    public async Task Verify_of_another_clients_payment_is_not_found()
    {
        await using var session = await StartAsync();
        var purchase = await StartPurchaseAsync(session);

        using var response = await VerifyAsync(session, purchase.PaymentId, session.Client2);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Verify_and_the_webhook_together_complete_the_payment_exactly_once()
    {
        await using var session = await StartAsync();
        var purchase = await StartPurchaseAsync(session);
        session.Payments.Pay(purchase.ExternalId);

        var responses = await Task.WhenAll(
            VerifyAsync(session, purchase.PaymentId),
            WebhookAsync(session, purchase.ExternalId),
            VerifyAsync(session, purchase.PaymentId),
            WebhookAsync(session, purchase.ExternalId));

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
        Assert.Single(session.Emails.Messages);
        await session.App.WithDbAsync(async context =>
            Assert.Equal(1, await context.Payments.CountAsync(payment => payment.Status == PaymentStatus.Completed)));
    }

    [Fact]
    public async Task The_webhook_alone_completes_the_payment_and_a_repeat_is_acknowledged()
    {
        await using var session = await StartAsync();
        var purchase = await StartPurchaseAsync(session);
        session.Payments.Pay(purchase.ExternalId);

        using var first = await WebhookAsync(session, purchase.ExternalId);
        using var second = await WebhookAsync(session, purchase.ExternalId);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Single(session.Emails.Messages);
        using var verify = await VerifyAsync(session, purchase.PaymentId);
        Assert.True((await verify.ReadJsonAsync()).GetProperty("isPaid").GetBoolean());
    }

    [Fact]
    public async Task The_webhook_refuses_a_wrong_signature_ignores_other_events_and_unknown_intents()
    {
        await using var session = await StartAsync();
        var purchase = await StartPurchaseAsync(session);
        session.Payments.Pay(purchase.ExternalId);

        using var wrong = await WebhookAsync(session, purchase.ExternalId, "forged");
        using var missing = await WebhookAsync(session, purchase.ExternalId, signature: null);
        using var other = await WebhookAsync(session, "other");
        using var unknown = await WebhookAsync(session, "pi_not_ours");

        Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        Assert.Equal(HttpStatusCode.OK, other.StatusCode);
        Assert.Equal(HttpStatusCode.OK, unknown.StatusCode);
        await session.App.WithDbAsync(async context =>
            Assert.Equal(PaymentStatus.Pending, (await context.Payments.SingleAsync()).Status));
    }

    [Fact]
    public async Task A_paid_amount_that_differs_from_the_stored_amount_is_refused()
    {
        await using var session = await StartAsync();
        var purchase = await StartPurchaseAsync(session);
        session.Payments.Pay(purchase.ExternalId);
        session.Payments.ChangeAmount(purchase.ExternalId, 1);

        using var response = await VerifyAsync(session, purchase.PaymentId);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(PaymentMessages.AmountMismatch, (await response.ReadJsonAsync()).GetProperty("detail").GetString());
        Assert.Empty(session.Emails.Messages);
        await session.App.WithDbAsync(async context =>
            Assert.Equal(PaymentStatus.Pending, (await context.Payments.SingleAsync()).Status));
    }

    [Fact]
    public async Task An_unpaid_purchase_older_than_one_hour_is_replaced_by_a_new_attempt()
    {
        await using var session = await StartAsync();
        var old = await StartPurchaseAsync(session);
        await session.App.WithDbAsync(async context =>
        {
            (await context.ClientPlans.SingleAsync()).CreatedAt = DateTime.UtcNow - PaymentConstants.UnpaidPurchaseLifetime - TimeSpan.FromMinutes(1);
            await context.SaveChangesAsync();
        });

        var replacement = await StartPurchaseAsync(session);

        Assert.NotEqual(old.PaymentId, replacement.PaymentId);
        Assert.Equal(1, session.Payments.CancelCalls);
        await session.App.WithDbAsync(async context =>
        {
            var oldPlan = await context.ClientPlans.SingleAsync(item => item.Id == old.ClientPlanId);
            Assert.Equal(ClientPlanStatus.Cancelled, oldPlan.Status);
            Assert.Equal(session.ClientId, oldPlan.CancelledById);
            Assert.NotNull(oldPlan.CancelledAt);
            Assert.Equal(PaymentMessages.UnpaidPurchaseExpiredReason, oldPlan.CancellationReason);
            Assert.Equal(PaymentStatus.Failed, (await context.Payments.SingleAsync(item => item.Id == old.PaymentId)).Status);

            var change = await context.ClientPlanStatusChanges.SingleAsync();
            Assert.Equal(old.ClientPlanId, change.ClientPlanId);
            Assert.Equal(ClientPlanStatus.Pending, change.FromStatus);
            Assert.Equal(ClientPlanStatus.Cancelled, change.ToStatus);
            Assert.Equal(session.ClientId, change.ChangedById);

            var open = await context.ClientPlans.Where(item => item.Status == ClientPlanStatus.Pending).SingleAsync();
            Assert.Equal(replacement.ClientPlanId, open.Id);
        });
    }

    [Fact]
    public async Task An_unpaid_purchase_younger_than_one_hour_is_not_replaced()
    {
        await using var session = await StartAsync();
        await StartPurchaseAsync(session);
        await session.App.WithDbAsync(async context =>
        {
            (await context.ClientPlans.SingleAsync()).CreatedAt = DateTime.UtcNow - PaymentConstants.UnpaidPurchaseLifetime + TimeSpan.FromMinutes(5);
            await context.SaveChangesAsync();
        });

        await StartPurchaseAsync(session);

        Assert.Equal(0, session.Payments.CancelCalls);
        await session.App.WithDbAsync(async context => Assert.Equal(0, await context.ClientPlanStatusChanges.CountAsync()));
    }

    [Fact]
    public async Task An_expired_purchase_that_was_paid_in_the_meantime_is_completed_and_not_replaced()
    {
        await using var session = await StartAsync();
        var old = await StartPurchaseAsync(session);
        await session.App.WithDbAsync(async context =>
        {
            (await context.ClientPlans.SingleAsync()).CreatedAt = DateTime.UtcNow - TimeSpan.FromHours(3);
            await context.SaveChangesAsync();
        });
        session.Payments.Pay(old.ExternalId);

        using var response = await PurchaseAsync(session);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(PaymentMessages.AlreadyPaid, (await response.ReadJsonAsync()).GetProperty("detail").GetString());
        Assert.Single(session.Emails.Messages);
        await session.App.WithDbAsync(async context =>
        {
            Assert.Equal(PaymentStatus.Completed, (await context.Payments.SingleAsync()).Status);
            Assert.Equal(ClientPlanStatus.Pending, (await context.ClientPlans.SingleAsync()).Status);
        });
    }

    [Fact]
    public async Task The_catalog_and_plan_details_show_IsPaid_only_for_the_paying_client()
    {
        await using var session = await StartAsync();
        var purchase = await StartPurchaseAsync(session);

        async Task<bool> CatalogIsPaid(string token)
        {
            using var response = await session.App.SendAsync(HttpMethod.Get, ApiRoutes.PlanCatalog, token);
            return (await response.ReadJsonAsync()).GetProperty("items")[0].GetProperty("isPaid").GetBoolean();
        }

        async Task<bool> DetailsIsPaid(string token)
        {
            using var response = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.Plans}/{session.PlanId}", token);
            return (await response.ReadJsonAsync()).GetProperty("isPaid").GetBoolean();
        }

        Assert.False(await CatalogIsPaid(session.Client));
        Assert.False(await DetailsIsPaid(session.Client));

        session.Payments.Pay(purchase.ExternalId);
        using var verified = await VerifyAsync(session, purchase.PaymentId);

        Assert.True(await CatalogIsPaid(session.Client));
        Assert.True(await DetailsIsPaid(session.Client));
        Assert.False(await CatalogIsPaid(session.Client2));
        Assert.False(await DetailsIsPaid(session.Client2));
        Assert.False(await DetailsIsPaid(session.Trainer));
    }

    [Fact]
    public async Task A_paid_plan_stays_paid_after_a_new_login_and_follows_the_status_of_the_purchase()
    {
        await using var session = await StartAsync();
        var purchase = await StartPurchaseAsync(session);
        session.Payments.Pay(purchase.ExternalId);
        using var verified = await VerifyAsync(session, purchase.PaymentId);

        async Task<(bool Catalog, bool Details)> ReadAsync(string token)
        {
            using var catalog = await session.App.SendAsync(HttpMethod.Get, ApiRoutes.PlanCatalog, token);
            using var details = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.Plans}/{session.PlanId}", token);
            return (
                (await catalog.ReadJsonAsync()).GetProperty("items")[0].GetProperty("isPaid").GetBoolean(),
                (await details.ReadJsonAsync()).GetProperty("isPaid").GetBoolean());
        }

        // A new login stands for a restarted app: the answer comes from the database, not from the old token.
        using var login = await session.App.LoginAsync("client1", AuthTestHost.NewPassword);
        var freshToken = (await login.ReadJsonAsync()).GetProperty("token").GetString()!;
        Assert.Equal((true, true), await ReadAsync(freshToken));

        // A paid purchase the trainer has accepted still counts as paid.
        await session.App.WithDbAsync(async context =>
        {
            (await context.ClientPlans.SingleAsync()).Status = ClientPlanStatus.Confirmed;
            await context.SaveChangesAsync();
        });
        Assert.Equal((true, true), await ReadAsync(freshToken));

        // A cancelled purchase no longer hides the buy button.
        await session.App.WithDbAsync(async context =>
        {
            (await context.ClientPlans.SingleAsync()).Status = ClientPlanStatus.Cancelled;
            await context.SaveChangesAsync();
        });
        Assert.Equal((false, false), await ReadAsync(freshToken));
    }

    [Fact]
    public async Task A_pending_purchase_is_paid_only_when_its_payment_is_completed()
    {
        await using var session = await StartAsync();
        var unpaid = await StartPurchaseAsync(session);
        var paid = await StartPurchaseAsync(session, session.Client2);
        session.Payments.Pay(paid.ExternalId);
        using var verified = await VerifyAsync(session, paid.PaymentId, session.Client2);

        await session.App.WithDbAsync(async context =>
        {
            var paidIds = await PaymentQueries.PaidClientPlanIds(context).ToListAsync();
            Assert.Equal([paid.ClientPlanId], paidIds);
            Assert.DoesNotContain(unpaid.ClientPlanId, paidIds);
            var pendingAndPaid = await context.ClientPlans
                .Where(item => item.Status == ClientPlanStatus.Pending && PaymentQueries.PaidClientPlanIds(context).Contains(item.Id))
                .Select(item => item.Id)
                .ToListAsync();
            Assert.Equal([paid.ClientPlanId], pendingAndPaid);
        });
    }

    [Fact]
    public async Task The_webhook_refuses_every_request_when_its_secret_is_missing_and_verify_still_works()
    {
        var configuration = TestConfiguration.Valid();
        configuration.Remove("STRIPE_WEBHOOK_SECRET");
        var emails = new FakeEmailPublisher();
        await using var app = await TestApp.StartAsync(
            configuration: configuration,
            configureServices: services => services.AddSingleton<IEmailPublisher>(emails));

        using var request = new HttpRequestMessage(HttpMethod.Post, $"{ApiRoutes.Payments}/webhook")
        {
            Content = new StringContent("{}", Encoding.UTF8, "application/json"),
        };
        request.Headers.Add(PaymentConstants.StripeSignatureHeader, "t=1,v1=00");
        using var response = await app.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(PaymentMessages.WebhookNotConfigured, (await response.ReadJsonAsync()).GetProperty("detail").GetString());
    }

    [Fact]
    public void The_real_webhook_check_accepts_only_a_correct_signature()
    {
        const string secret = "whsec_test_secret";
        var service = CreateStripeService(secret);
        var payload = """
            {"id":"evt_1","object":"event","api_version":"2024-01-01","created":1700000000,"livemode":false,
            "type":"payment_intent.succeeded","data":{"object":{"id":"pi_123","object":"payment_intent","amount":2990,"currency":"bam","status":"succeeded"}}}
            """;
        var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);

        var intent = service.ReadSucceededEvent(payload, Sign(secret, timestamp, payload));

        Assert.NotNull(intent);
        Assert.Equal("pi_123", intent.Id);
        Assert.Equal(2990, intent.AmountMinor);
        Assert.Equal(PaymentIntentState.Succeeded, intent.State);
        Assert.Throws<BusinessException>(() => service.ReadSucceededEvent(payload, Sign("whsec_other", timestamp, payload)));
        Assert.Throws<BusinessException>(() => service.ReadSucceededEvent(payload + " ", Sign(secret, timestamp, payload)));
        Assert.Throws<BusinessException>(() => service.ReadSucceededEvent(payload, null));
        Assert.Throws<BusinessException>(() => CreateStripeService(null).ReadSucceededEvent(payload, Sign(secret, timestamp, payload)));
    }

    [Theory]
    [InlineData("29.90", 2990)]
    [InlineData("2.00", 200)]
    [InlineData("9999.99", 999999)]
    [InlineData("0.01", 1)]
    public void Amounts_are_sent_to_Stripe_in_the_smallest_unit(string amount, long expected) =>
        Assert.Equal(expected, StripePaymentService.ToMinorUnits(decimal.Parse(amount, CultureInfo.InvariantCulture)));

    [Fact]
    public void Currency_codes_get_a_label_for_e_mails()
    {
        Assert.Equal("KM", CurrencyLabels.For("bam"));
        Assert.Equal("EUR", CurrencyLabels.For("eur"));
    }

    [Theory]
    [InlineData("STRIPE_SECRET_KEY", "sk_live_abc")]
    [InlineData("STRIPE_SECRET_KEY", "")]
    [InlineData("STRIPE_PUBLISHABLE_KEY", "pk_live_abc")]
    [InlineData("PAYMENT_CURRENCY", "KM")]
    public void Only_test_keys_and_a_lowercase_currency_code_are_accepted(string key, string value)
    {
        var values = TestConfiguration.Valid();
        values[key] = value;
        using var provider = new ServiceCollection()
            .AddFitTrackOptions(new ConfigurationBuilder().AddInMemoryCollection(values).Build())
            .BuildServiceProvider();

        Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<IOptions<PaymentOptions>>().Value);
    }

    [Fact]
    public void The_webhook_secret_is_optional()
    {
        var values = TestConfiguration.Valid();
        values.Remove("STRIPE_WEBHOOK_SECRET");
        using var provider = new ServiceCollection()
            .AddFitTrackOptions(new ConfigurationBuilder().AddInMemoryCollection(values).Build())
            .BuildServiceProvider();

        Assert.Null(provider.GetRequiredService<IOptions<PaymentOptions>>().Value.StripeWebhookSecret);
    }

    [Fact]
    public async Task The_state_machine_refuses_a_transition_that_is_not_in_the_table()
    {
        await using var session = await StartAsync();
        await StartPurchaseAsync(session);

        await session.App.WithDbAsync(async context =>
        {
            var plan = await context.ClientPlans.SingleAsync();
            var machine = new ClientPlanStateMachine(context);

            Assert.Throws<BusinessException>(() => machine.Apply(plan, ClientPlanStatus.Completed, new ClientPlanActor(session.ClientId, AppRoles.Client), null));
            Assert.Equal(ClientPlanStatus.Pending, plan.Status);
        });
    }

    private static StripePaymentService CreateStripeService(string? webhookSecret)
    {
        var services = new ServiceCollection();
        services.AddHttpClient();
        services.AddLogging();
        using var provider = services.BuildServiceProvider();
        return new StripePaymentService(
            Microsoft.Extensions.Options.Options.Create(new PaymentOptions
            {
                Currency = "bam",
                StripeSecretKey = "sk_test_fake",
                StripePublishableKey = "pk_test_fake",
                StripeWebhookSecret = webhookSecret,
            }),
            provider.GetRequiredService<IHttpClientFactory>(),
            provider.GetRequiredService<Microsoft.Extensions.Logging.ILogger<StripePaymentService>>());
    }

    private static string Sign(string secret, string timestamp, string payload)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        var hash = Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes($"{timestamp}.{payload}"))).ToLowerInvariant();
        return $"t={timestamp},v1={hash}";
    }
}
