using FitTrack.Api.Constants;
using FitTrack.Api.Data;
using FitTrack.Api.Dtos.Common;
using FitTrack.Api.Dtos.Reports;
using FitTrack.Api.Entities.Enums;
using FitTrack.Api.Exceptions;
using FitTrack.Api.Services.Payments;
using Microsoft.EntityFrameworkCore;

namespace FitTrack.Api.Services.Reports;

// The data behind the admin's PDF reports. Days and months are UTC.
public sealed class ReportService(FitTrackDbContext context) : IReportService
{
    // Revenue as on the dashboard: what was paid and not given back, in the month of the payment.
    public async Task<RevenueReportResponse> GetRevenueAsync(
        PagedRequest paging,
        RevenueReportRequest request,
        CancellationToken cancellationToken)
    {
        var (start, end) = Instants(request);
        // A fully refunded sale adds nothing and is not a sale.
        var payments = PaymentQueries.PaidPayments(context)
            .Where(payment => payment.PaidAt >= start && payment.PaidAt < end)
            .Where(payment => payment.Amount > payment.RefundedAmount);

        if (request.TrainerId is { } trainerId)
        {
            var isTrainer = await context.Users.AnyAsync(
                user => user.Id == trainerId && user.Role.Name == AppRoles.Trainer,
                cancellationToken);
            if (!isTrainer)
            {
                throw new BusinessException(
                    ReportMessages.UnknownTrainer,
                    new Dictionary<string, string[]> { ["trainerId"] = [ReportMessages.UnknownTrainer] });
            }

            payments = payments.Where(payment => payment.ClientPlan.Plan.TrainerId == trainerId);
        }

        var rows = await payments
            .GroupBy(payment => new
            {
                payment.PaidAt!.Value.Year,
                payment.PaidAt!.Value.Month,
                payment.ClientPlan.Plan.TrainerId,
                payment.ClientPlan.Plan.Trainer!.FirstName,
                payment.ClientPlan.Plan.Trainer!.LastName,
            })
            .OrderBy(group => group.Key.Year)
            .ThenBy(group => group.Key.Month)
            .ThenBy(group => group.Key.FirstName)
            .ThenBy(group => group.Key.LastName)
            .ThenBy(group => group.Key.TrainerId)
            .Select(group => new
            {
                group.Key.Year,
                group.Key.Month,
                group.Key.FirstName,
                group.Key.LastName,
                Revenue = group.Sum(payment => payment.Amount - payment.RefundedAmount),
                SoldPlans = group.Count(),
            })
            .ToPagedResultAsync(paging, cancellationToken);

        var totals = await payments
            .GroupBy(_ => 1)
            .Select(group => new
            {
                Revenue = group.Sum(payment => payment.Amount - payment.RefundedAmount),
                SoldPlans = group.Count(),
            })
            .SingleOrDefaultAsync(cancellationToken);

        return new RevenueReportResponse(
            Page(rows, row => new RevenueReportRowResponse(
                row.Year, row.Month, $"{row.FirstName} {row.LastName}", row.Revenue, row.SoldPlans)),
            totals?.Revenue ?? 0m,
            totals?.SoldPlans ?? 0,
            DateTime.UtcNow);
    }

    // Every client account, also the deactivated ones and those without any activity.
    public async Task<UserActivityReportResponse> GetUserActivityAsync(
        PagedRequest paging,
        UserActivityReportRequest request,
        CancellationToken cancellationToken)
    {
        var (start, end) = Instants(request);
        var from = request.From!.Value;
        var to = request.To!.Value;

        var clients = context.Users.Where(user => user.Role.Name == AppRoles.Client);
        var term = request.Search?.Trim();
        if (!string.IsNullOrEmpty(term))
        {
            clients = clients.Where(user =>
                user.Username.Contains(term)
                || user.FirstName.Contains(term)
                || user.LastName.Contains(term));
        }

        var workouts = context.WorkoutLogs.Where(workout =>
            workout.Status == WorkoutLogStatus.Completed && workout.StartedAt >= start && workout.StartedAt < end);
        var healthLogs = context.HealthLogs.Where(log => log.Date >= from && log.Date <= to);
        // A purchase that ran on at least one day of the period. Pending and cancelled ones do not count.
        var plans = context.ClientPlans.Where(clientPlan =>
            (clientPlan.Status == ClientPlanStatus.Confirmed || clientPlan.Status == ClientPlanStatus.Completed)
            && clientPlan.StartDate <= to
            && clientPlan.EndDate >= from);

        var rows = await clients
            .OrderByDescending(user => workouts.Count(workout => workout.UserId == user.Id))
            .ThenBy(user => user.FirstName)
            .ThenBy(user => user.LastName)
            .ThenBy(user => user.Id)
            .Select(user => new UserActivityRowResponse(
                user.FirstName + " " + user.LastName,
                user.Username,
                user.IsActive,
                workouts.Count(workout => workout.UserId == user.Id),
                healthLogs.Count(log => log.UserId == user.Id),
                plans.Count(clientPlan => clientPlan.ClientId == user.Id)))
            .ToPagedResultAsync(paging, cancellationToken);

        var clientIds = clients.Select(user => user.Id);
        var totalWorkouts = await workouts
            .CountAsync(workout => clientIds.Contains(workout.UserId), cancellationToken);
        var totalHealthLogs = await healthLogs
            .CountAsync(log => clientIds.Contains(log.UserId), cancellationToken);
        var totalPlans = await plans
            .CountAsync(clientPlan => clientIds.Contains(clientPlan.ClientId), cancellationToken);

        return new UserActivityReportResponse(rows, totalWorkouts, totalHealthLogs, totalPlans, DateTime.UtcNow);
    }

    // The period as instants: from the start of the first day up to, not including, the day after the last one.
    private static (DateTime Start, DateTime End) Instants(ReportPeriodRequest request) =>
        (request.From!.Value.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc),
            request.To!.Value.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));

    private static PagedResult<TResult> Page<TSource, TResult>(
        PagedResult<TSource> page,
        Func<TSource, TResult> map) => new()
        {
            Items = page.Items.Select(map).ToList(),
            Page = page.Page,
            PageSize = page.PageSize,
            TotalCount = page.TotalCount,
        };
}
