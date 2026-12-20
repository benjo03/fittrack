using FitTrack.Api.Constants;
using FitTrack.Api.Data;
using FitTrack.Api.Services.Payments;
using Microsoft.EntityFrameworkCore;

namespace FitTrack.Api.Services.Plans;

// Batch statistics for a page of plans: one grouped query each, never one query per plan.
public static class PlanQueries
{
    public static async Task<Dictionary<int, int>> ActiveClientCountsAsync(
        FitTrackDbContext context,
        IReadOnlyCollection<int> planIds,
        CancellationToken cancellationToken) =>
        await context.ClientPlans
            .Where(item => planIds.Contains(item.PlanId) && ClientPlanStatusGroups.Active.Contains(item.Status))
            .GroupBy(item => item.PlanId)
            .Select(group => new { group.Key, Count = group.Count() })
            .ToDictionaryAsync(group => group.Key, group => group.Count, cancellationToken);

    // Plans the client has paid for and still holds (Pending or Confirmed). Unpaid attempts do not count.
    public static async Task<HashSet<int>> PaidPlanIdsAsync(
        FitTrackDbContext context,
        int clientId,
        IReadOnlyCollection<int> planIds,
        CancellationToken cancellationToken)
    {
        var paid = PaymentQueries.PaidClientPlanIds(context);
        var ids = await context.ClientPlans
            .Where(item => item.ClientId == clientId
                && planIds.Contains(item.PlanId)
                && ClientPlanStatusGroups.Active.Contains(item.Status)
                && paid.Contains(item.Id))
            .Select(item => item.PlanId)
            .ToListAsync(cancellationToken);
        return ids.ToHashSet();
    }

    // Reviews belong to a ClientPlan, which points at the catalog plan that was bought.
    public static async Task<Dictionary<int, PlanRating>> RatingsAsync(
        FitTrackDbContext context,
        IReadOnlyCollection<int> planIds,
        CancellationToken cancellationToken)
    {
        var rows = await context.Reviews
            .Where(review => planIds.Contains(review.ClientPlan.PlanId))
            .GroupBy(review => review.ClientPlan.PlanId)
            .Select(group => new { group.Key, Average = group.Average(review => (double)review.Rating), Count = group.Count() })
            .ToListAsync(cancellationToken);

        return rows.ToDictionary(row => row.Key, row => new PlanRating(PlanMappings.RoundRating(row.Average), row.Count));
    }
}

public readonly record struct PlanRating(double? Average, int Count);
