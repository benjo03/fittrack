using FitTrack.Api.Services.Recommender;
using Microsoft.AspNetCore.Mvc.Filters;

namespace FitTrack.Api.Filters;

// Runs after an action whose save succeeded and committed, so the recommendation can never block or undo that save.
public sealed class RefreshRecommendationFilter(IRecommendationService recommendations) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var executed = await next();
        if (executed.Exception is null)
        {
            await recommendations.RefreshAsync(context.HttpContext.RequestAborted);
        }
    }
}
