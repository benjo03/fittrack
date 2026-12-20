using FitTrack.Api.Constants;
using FitTrack.Api.Data;
using FitTrack.Api.Dtos.Common;
using FitTrack.Api.Dtos.Plans;
using FitTrack.Api.Services.CurrentUser;
using Microsoft.EntityFrameworkCore;

namespace FitTrack.Api.Services.Plans;

// The client catalog: published plans of active trainers. Filtering, sorting and paging all run in the database.
public sealed class PlanCatalogService(FitTrackDbContext context, ICurrentUserService currentUser) : IPlanCatalogService
{
    public async Task<PagedResult<CatalogPlanResponse>> ListAsync(
        PagedRequest paging,
        CatalogFilter filter,
        CancellationToken cancellationToken)
    {
        var plans = context.Plans
            .AsNoTracking()
            .Where(plan => plan.IsTemplate && plan.IsPublished && !plan.IsDeleted && plan.Trainer!.IsActive);

        var term = filter.Search?.Trim();
        if (!string.IsNullOrEmpty(term))
        {
            plans = plans.Where(plan => plan.Name.Contains(term));
        }

        if (filter.SplitTypeId is { } splitTypeId)
        {
            plans = plans.Where(plan => plan.SplitTypeId == splitTypeId);
        }

        if (filter.TrainerId is { } trainerId)
        {
            plans = plans.Where(plan => plan.TrainerId == trainerId);
        }

        if (filter.MinWeeks is { } minWeeks)
        {
            plans = plans.Where(plan => plan.DurationWeeks >= minWeeks);
        }

        if (filter.MaxWeeks is { } maxWeeks)
        {
            plans = plans.Where(plan => plan.DurationWeeks <= maxWeeks);
        }

        if (filter.MinPrice is { } minPrice)
        {
            plans = plans.Where(plan => plan.Price >= minPrice);
        }

        if (filter.MaxPrice is { } maxPrice)
        {
            plans = plans.Where(plan => plan.Price <= maxPrice);
        }

        // One grouped query for all ratings, joined to the plans, so sorting by rating needs no query per plan.
        var ratings = context.Reviews
            .GroupBy(review => review.ClientPlan.PlanId)
            .Select(group => new { PlanId = group.Key, Average = (double?)group.Average(review => (double)review.Rating), Count = (int?)group.Count() });

        var joined =
            from plan in plans
            join rating in ratings on plan.Id equals rating.PlanId into planRatings
            from rating in planRatings.DefaultIfEmpty()
            select new { Plan = plan, Average = rating.Average, Count = rating.Count ?? 0 };

        var ordered = filter.Sort switch
        {
            PlanSort.Rating => joined.OrderByDescending(item => item.Average ?? 0).ThenByDescending(item => item.Count).ThenByDescending(item => item.Plan.Id),
            PlanSort.PriceAscending => joined.OrderBy(item => item.Plan.Price).ThenByDescending(item => item.Plan.Id),
            PlanSort.PriceDescending => joined.OrderByDescending(item => item.Plan.Price).ThenByDescending(item => item.Plan.Id),
            _ => joined.OrderByDescending(item => item.Plan.CreatedAt).ThenByDescending(item => item.Plan.Id),
        };

        var page = await ordered
            .Select(item => new CatalogRow(
                item.Plan.Id,
                item.Plan.Name,
                item.Plan.Description,
                item.Plan.SplitType.Name,
                item.Plan.DurationWeeks!.Value,
                item.Plan.Price,
                item.Plan.TrainerId!.Value,
                item.Plan.Trainer!.FirstName + " " + item.Plan.Trainer.LastName,
                item.Plan.Workouts.Count,
                item.Average,
                item.Count,
                item.Plan.CreatedAt))
            .ToPagedResultAsync(paging, cancellationToken);

        var paidPlanIds = await PlanQueries.PaidPlanIdsAsync(
            context, currentUser.UserId, page.Items.Select(row => row.Id).ToList(), cancellationToken);

        return new PagedResult<CatalogPlanResponse>
        {
            Items = page.Items
                .Select(row => new CatalogPlanResponse(
                    row.Id,
                    row.Name,
                    row.Description,
                    row.SplitTypeName,
                    row.DurationWeeks,
                    row.Price,
                    ImageUrl: null,
                    row.TrainerId,
                    row.TrainerName,
                    row.WorkoutCount,
                    row.Average is { } average ? PlanMappings.RoundRating(average) : null,
                    row.ReviewCount,
                    paidPlanIds.Contains(row.Id),
                    row.CreatedAt))
                .ToList(),
            Page = page.Page,
            PageSize = page.PageSize,
            TotalCount = page.TotalCount,
        };
    }

    private sealed record CatalogRow(
        int Id,
        string Name,
        string? Description,
        string SplitTypeName,
        int DurationWeeks,
        decimal Price,
        int TrainerId,
        string TrainerName,
        int WorkoutCount,
        double? Average,
        int ReviewCount,
        DateTime CreatedAt);
}
