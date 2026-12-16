using FitTrack.Api.Constants;
using FitTrack.Api.Data;
using FitTrack.Api.Middleware;
using FitTrack.Api.Options;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddFitTrackOptions(builder.Configuration);
builder.Services.AddFitTrackData();
builder.Services.AddFitTrackApi(builder.Environment);
builder.Services.AddHealthChecks();

var app = builder.Build();

app.UseFitTrackPipeline();

// Plain liveness endpoint for the Docker healthcheck: no authorization policy, no data in the response.
app.MapHealthChecks(ApiRoutes.Health);

app.Logger.LogInformation("FitTrack API starting in the {Environment} environment", app.Environment.EnvironmentName);

app.Run();

public partial class Program
{
}
