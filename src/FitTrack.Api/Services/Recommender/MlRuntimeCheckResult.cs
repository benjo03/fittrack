namespace FitTrack.Api.Services.Recommender;

public sealed record MlRuntimeCheckResult(float PredictedValue, float ReloadedValue, int ContributionCount);
