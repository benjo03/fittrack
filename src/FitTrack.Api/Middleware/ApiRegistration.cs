using FitTrack.Api.Constants;
using FitTrack.Api.Services.CurrentUser;
using Microsoft.Extensions.Options;
using AspNetCorsOptions = Microsoft.AspNetCore.Cors.Infrastructure.CorsOptions;
using FitTrackCorsOptions = FitTrack.Api.Options.CorsOptions;

namespace FitTrack.Api.Middleware;

public static class ApiRegistration
{
    private const string CorsPolicyName = "FitTrackCors";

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
            services.AddSwaggerGen();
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

        if (app.Environment.IsDevelopment())
        {
            app.UseSwagger();
            app.UseSwaggerUI();
        }

        return app;
    }
}
