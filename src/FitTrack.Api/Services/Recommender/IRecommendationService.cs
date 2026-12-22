using FitTrack.Api.Dtos.Recommendations;

namespace FitTrack.Api.Services.Recommender;

public interface IRecommendationService
{
    // Calculates from the current data and stores a row when the result differs from the latest one.
    Task<RecommendationResponse> GetCurrentAsync(CancellationToken cancellationToken);

    // The same, for after a save: a failure is logged and never reaches the caller.
    Task RefreshAsync(CancellationToken cancellationToken);
}
