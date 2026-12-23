using FitTrack.Api.Constants;
using FitTrack.Api.Data;
using FitTrack.Api.Dtos.Dashboard;
using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace FitTrack.Api.Services.Dashboard;

// Revenue is what was paid and not given back: Completed and Refunded payments, net of the refunded amount.
// Pending and Failed payments never count. Months are UTC months of the payment.
public sealed class DashboardService(FitTrackDbContext context, IMemoryCache cache) : IDashboardService
{
    public async Task<DashboardResponse> GetAsync(DashboardRequest request, CancellationToken cancellationToken)
    {
        var key = CacheKey(request.Months);
        if (!request.Refresh && cache.TryGetValue(key, out DashboardResponse? cached) && cached is not null)
        {
            return cached;
        }

        var response = await BuildAsync(request.Months, cancellationToken);
        if (request.Refresh)
        {
            // The totals are part of every period, so the other periods must not keep older ones.
            foreach (var months in DashboardConstants.Periods)
            {
                cache.Remove(CacheKey(months));
            }
        }

        cache.Set(key, response, TimeSpan.FromSeconds(DashboardConstants.CacheSeconds));
        return response;
    }

    private static string CacheKey(int months) => $"{DashboardConstants.CacheKeyPrefix}{months}";

    private async Task<DashboardResponse> BuildAsync(int months, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var firstMonth = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(1 - months);

        var totalRevenue = await PaidPayments()
            .SumAsync(payment => payment.Amount - payment.RefundedAmount, cancellationToken);
        var activePlans = await context.ClientPlans
            .CountAsync(clientPlan => clientPlan.Status == ClientPlanStatus.Confirmed, cancellationToken);
        var trainers = await context.Users.CountAsync(
            user => user.IsActive
                && user.Role.Name == AppRoles.Trainer
                && context.TrainerVerifications.Any(verification =>
                    verification.TrainerId == user.Id && verification.Status == TrainerVerificationStatus.Verified),
            cancellationToken);
        var clients = await context.Users
            .CountAsync(user => user.IsActive && user.Role.Name == AppRoles.Client, cancellationToken);

        var inPeriod = PaidPayments().Where(payment => payment.PaidAt >= firstMonth);

        return new DashboardResponse(
            totalRevenue,
            activePlans,
            trainers,
            clients,
            await MonthlyRevenueAsync(inPeriod, firstMonth, months, cancellationToken),
            await TopTrainersAsync(inPeriod, cancellationToken),
            now);
    }

    private IQueryable<Payment> PaidPayments() => context.Payments
        .Where(payment => payment.Status == PaymentStatus.Completed || payment.Status == PaymentStatus.Refunded);

    // One row per month of the period, also for the months without revenue.
    private static async Task<IReadOnlyList<MonthlyRevenueResponse>> MonthlyRevenueAsync(
        IQueryable<Payment> payments,
        DateTime firstMonth,
        int months,
        CancellationToken cancellationToken)
    {
        var rows = await payments
            .GroupBy(payment => new { payment.PaidAt!.Value.Year, payment.PaidAt!.Value.Month })
            .Select(group => new
            {
                group.Key.Year,
                group.Key.Month,
                Revenue = group.Sum(payment => payment.Amount - payment.RefundedAmount),
            })
            .ToDictionaryAsync(row => (row.Year, row.Month), row => row.Revenue, cancellationToken);

        return Enumerable.Range(0, months)
            .Select(offset => firstMonth.AddMonths(offset))
            .Select(month => new MonthlyRevenueResponse(
                month.Year, month.Month, rows.GetValueOrDefault((month.Year, month.Month))))
            .ToList();
    }

    // A deactivated trainer stays in the list: the revenue is history. A fully refunded sale is not a sale.
    private static async Task<IReadOnlyList<TopTrainerResponse>> TopTrainersAsync(
        IQueryable<Payment> payments,
        CancellationToken cancellationToken)
    {
        var rows = await payments
            .GroupBy(payment => new
            {
                payment.ClientPlan.Plan.TrainerId,
                payment.ClientPlan.Plan.Trainer!.FirstName,
                payment.ClientPlan.Plan.Trainer!.LastName,
            })
            .Select(group => new
            {
                group.Key.TrainerId,
                group.Key.FirstName,
                group.Key.LastName,
                Revenue = group.Sum(payment => payment.Amount - payment.RefundedAmount),
                SoldPlans = group.Count(payment => payment.Amount > payment.RefundedAmount),
            })
            .Where(row => row.Revenue > 0)
            .OrderByDescending(row => row.Revenue)
            .ThenBy(row => row.FirstName)
            .ThenBy(row => row.LastName)
            .ThenBy(row => row.TrainerId)
            .Take(DashboardConstants.TopTrainerCount)
            .ToListAsync(cancellationToken);

        return rows
            .Select(row => new TopTrainerResponse($"{row.FirstName} {row.LastName}", row.Revenue, row.SoldPlans))
            .ToList();
    }
}
