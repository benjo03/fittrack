using System.Text.Json.Serialization;
using FitTrack.Api.Constants;
using FitTrack.Api.Services.Auth;
using FitTrack.Api.Services.CurrentUser;
using FitTrack.Api.Services.Dashboard;
using FitTrack.Api.Services.Exercises;
using FitTrack.Api.Services.Health;
using FitTrack.Api.Hubs;
using FitTrack.Api.Services.Messaging;
using FitTrack.Api.Services.News;
using FitTrack.Api.Services.Chat;
using FitTrack.Api.Services.Notifications;
using FitTrack.Api.Services.Payments;
using FitTrack.Api.Services.Progress;
using FitTrack.Api.Services.Plans;
using FitTrack.Api.Services.Recommender;
using FitTrack.Api.Services.ReferenceData;
using FitTrack.Api.Services.Reports;
using FitTrack.Api.Services.TrainerClients;
using FitTrack.Api.Services.Verification;
using FitTrack.Api.Services.Workouts;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;
using AspNetCorsOptions = Microsoft.AspNetCore.Cors.Infrastructure.CorsOptions;
using FitTrackCorsOptions = FitTrack.Api.Options.CorsOptions;

namespace FitTrack.Api.Middleware;

public static class ApiRegistration
{
    private const string CorsPolicyName = "FitTrackCors";
    private const string BearerSchemeName = "Bearer";

    public static IServiceCollection AddFitTrackApi(this IServiceCollection services, IHostEnvironment environment)
    {
        services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
        {
            // Used for the responses written by the status code pages (for example an unknown route).
            var problem = context.ProblemDetails;
            problem.Title = ErrorMessages.ForStatus(problem.Status ?? context.HttpContext.Response.StatusCode);
            problem.Extensions[ExceptionHandlingMiddleware.TraceIdKey] = context.HttpContext.TraceIdentifier;
        });

        services.AddMemoryCache();
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUserService, CurrentUserService>();
        services.AddFitTrackAuth();
        services.AddFitTrackMessaging();
        services.AddFitTrackRecommender();
        services.AddFitTrackReferenceData();
        services.AddFitTrackExercises();
        services.AddFitTrackVerification();
        services.AddFitTrackPlans();
        services.AddFitTrackTrainerClients();
        services.AddFitTrackPayments();
        services.AddFitTrackNotifications();
        services.AddFitTrackChat();
        services.AddFitTrackNews();
        services.AddFitTrackWorkouts();
        services.AddFitTrackProgress();
        services.AddFitTrackHealth();
        services.AddFitTrackDashboard();
        services.AddFitTrackReports();
        services.AddSignalR()
            .AddJsonProtocol(options =>
                options.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter(namingPolicy: null, allowIntegerValues: false)));
        AddControllersWithValidation(services);

        services.AddCors();
        services.AddOptions<AspNetCorsOptions>()
            .Configure<IOptions<FitTrackCorsOptions>>((cors, allowedOrigins) =>
                cors.AddPolicy(CorsPolicyName, policy => policy
                    .WithOrigins(allowedOrigins.Value.GetOrigins().ToArray())
                    .AllowAnyHeader()
                    .AllowAnyMethod()));

        if (environment.IsDevelopment())
        {
            services.AddEndpointsApiExplorer();
            AddSwaggerWithBearer(services);
        }

        return services;
    }

    public static WebApplication UseFitTrackPipeline(this WebApplication app)
    {
        // Logging is outermost so its duration and status include everything below it.
        app.UseMiddleware<RequestLoggingMiddleware>();
        app.UseMiddleware<ExceptionHandlingMiddleware>();
        app.UseStatusCodePages();
        app.UseCors(CorsPolicyName);
        app.UseAuthentication();
        app.UseAuthorization();

        if (app.Environment.IsDevelopment())
        {
            app.UseSwagger();
            app.UseSwaggerUI();
        }

        app.MapControllers();
        app.MapHub<NotificationHub>(NotificationConstants.HubPath);
        app.MapHub<ChatHub>(ChatConstants.HubPath);

        return app;
    }

    private static void AddControllersWithValidation(IServiceCollection services) =>
        services.AddControllers(options =>
            {
                // Required fields carry [Required] with a Bosnian message, so the English implicit one is off.
                options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
                options.ModelBindingMessageProvider.SetAttemptedValueIsInvalidAccessor((_, _) => ValidationMessages.InvalidValue);
                options.ModelBindingMessageProvider.SetValueIsInvalidAccessor(_ => ValidationMessages.InvalidValue);
            })
            .AddApplicationPart(typeof(ApiRegistration).Assembly)
            .AddJsonOptions(options =>
                options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(namingPolicy: null, allowIntegerValues: false)))
            .ConfigureApiBehaviorOptions(options => options.InvalidModelStateResponseFactory = ValidationResponses.Create);

    private static void AddSwaggerWithBearer(IServiceCollection services) =>
        services.AddSwaggerGen(options =>
        {
            options.AddSecurityDefinition(BearerSchemeName, new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
            });
            options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference(BearerSchemeName, document)] = [],
            });
        });
}
