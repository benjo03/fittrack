using FitTrack.Api.Constants;
using FitTrack.Api.Data;
using FitTrack.Api.Dtos.Common;
using FitTrack.Api.Dtos.Health;
using FitTrack.Api.Dtos.TrainerClients;
using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;
using FitTrack.Api.Exceptions;
using FitTrack.Api.Services.CurrentUser;
using FitTrack.Api.Services.Health;
using Microsoft.EntityFrameworkCore;

namespace FitTrack.Api.Services.TrainerClients;

// The clients of the signed in trainer: everyone with a Confirmed plan of that trainer. Anyone else does not
// exist for the trainer.
public sealed class TrainerClientService(FitTrackDbContext context, ICurrentUserService currentUser) : ITrainerClientService
{
    public async Task<PagedResult<TrainerClientResponse>> ListAsync(
        PagedRequest paging,
        TrainerClientFilter filter,
        CancellationToken cancellationToken)
    {
        var trainerId = currentUser.UserId;
        var confirmed = ConfirmedPlans(trainerId);
        var query = context.Users.AsNoTracking().Where(user => confirmed.Any(item => item.ClientId == user.Id));

        var term = filter.Search?.Trim();
        if (!string.IsNullOrEmpty(term))
        {
            query = query.Where(user =>
                user.FirstName.Contains(term)
                || user.LastName.Contains(term)
                || confirmed.Any(item => item.ClientId == user.Id && item.Plan.Name.Contains(term)));
        }

        var page = await query
            .OrderBy(user => user.LastName)
            .ThenBy(user => user.FirstName)
            .ThenBy(user => user.Id)
            .Select(user => new ClientRow(user.Id, user.FirstName + " " + user.LastName))
            .ToPagedResultAsync(paging, cancellationToken);

        return new PagedResult<TrainerClientResponse>
        {
            Items = await ToResponsesAsync(trainerId, page.Items, cancellationToken),
            Page = page.Page,
            PageSize = page.PageSize,
            TotalCount = page.TotalCount,
        };
    }

    public async Task<TrainerClientResponse> GetAsync(int clientId, CancellationToken cancellationToken)
    {
        var trainerId = currentUser.UserId;
        var confirmed = ConfirmedPlans(trainerId);
        var client = await context.Users
            .AsNoTracking()
            .Where(user => user.Id == clientId && confirmed.Any(item => item.ClientId == user.Id))
            .Select(user => new ClientRow(user.Id, user.FirstName + " " + user.LastName))
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException(TrainerClientMessages.NotFound);

        return (await ToResponsesAsync(trainerId, [client], cancellationToken))[0];
    }

    public async Task<PagedResult<HealthLogResponse>> ListHealthLogsAsync(
        int clientId,
        PagedRequest paging,
        HealthLogFilter filter,
        CancellationToken cancellationToken)
    {
        var trainerId = currentUser.UserId;
        if (!await ConfirmedPlans(trainerId).AnyAsync(item => item.ClientId == clientId, cancellationToken))
        {
            throw new NotFoundException(TrainerClientMessages.NotFound);
        }

        return await HealthLogQueries.PageAsync(context, clientId, paging, filter, cancellationToken);
    }

    private IQueryable<ClientPlan> ConfirmedPlans(int trainerId) =>
        context.ClientPlans
            .AsNoTracking()
            .Where(item => item.Plan.TrainerId == trainerId && item.Status == ClientPlanStatus.Confirmed);

    // Four queries for the whole page, whatever its size: plans, finished workouts, weights and unread messages.
    private async Task<List<TrainerClientResponse>> ToResponsesAsync(
        int trainerId,
        IReadOnlyList<ClientRow> clients,
        CancellationToken cancellationToken)
    {
        if (clients.Count == 0)
        {
            return [];
        }

        var clientIds = clients.Select(client => client.Id).ToList();
        var plans = await ConfirmedPlans(trainerId)
            .Where(item => clientIds.Contains(item.ClientId))
            .OrderByDescending(item => item.StartDate)
            .ThenByDescending(item => item.Id)
            .Select(item => new PlanRow(item.Id, item.ClientId, item.Plan.Name, item.StartDate!.Value, item.EndDate!.Value))
            .ToListAsync(cancellationToken);

        var planIds = plans.Select(plan => plan.Id).ToList();
        var workouts = await context.WorkoutLogs
            .AsNoTracking()
            .Where(log => log.ClientPlanId != null
                && planIds.Contains(log.ClientPlanId.Value)
                && log.Status == WorkoutLogStatus.Completed)
            .GroupBy(log => log.ClientPlanId!.Value)
            .Select(group => new { ClientPlanId = group.Key, Count = group.Count() })
            .ToDictionaryAsync(row => row.ClientPlanId, row => row.Count, cancellationToken);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var windowStart = today.AddDays(1 - TrainerClientLimits.WeightTrendDays);
        var weights = await context.Users
            .AsNoTracking()
            .Where(user => clientIds.Contains(user.Id))
            .Select(user => new
            {
                user.Id,
                Latest = context.HealthLogs
                    .Where(log => log.UserId == user.Id)
                    .OrderByDescending(log => log.Date)
                    .Select(log => new { log.Date, log.WeightKg })
                    .FirstOrDefault(),
                First = context.HealthLogs
                    .Where(log => log.UserId == user.Id && log.Date >= windowStart)
                    .OrderBy(log => log.Date)
                    .Select(log => new { log.Date, log.WeightKg })
                    .FirstOrDefault(),
            })
            .ToDictionaryAsync(row => row.Id, cancellationToken);

        var unread = await context.Messages
            .AsNoTracking()
            .Where(message => message.ClientPlan.Plan.TrainerId == trainerId
                && clientIds.Contains(message.ClientPlan.ClientId)
                && message.SenderId != trainerId
                && message.ReadAt == null)
            .GroupBy(message => message.ClientPlan.ClientId)
            .Select(group => new { ClientId = group.Key, Count = group.Count() })
            .ToDictionaryAsync(row => row.ClientId, row => row.Count, cancellationToken);

        var plansByClient = plans.ToLookup(plan => plan.ClientId);
        return clients
            .Select(client =>
            {
                var latest = weights[client.Id].Latest;
                var first = weights[client.Id].First;
                return new TrainerClientResponse(
                    client.Id,
                    client.Name,
                    plansByClient[client.Id].Select(plan => ToPlan(plan, today, workouts.GetValueOrDefault(plan.Id))).ToList(),
                    latest?.WeightKg,
                    latest?.Date,
                    latest is not null && first is not null && first.Date < latest.Date ? latest.WeightKg - first.WeightKg : null,
                    unread.GetValueOrDefault(client.Id));
            })
            .ToList();
    }

    // A plan stays Confirmed after its last day until someone completes it, so the day stops at the total.
    private static TrainerClientPlanResponse ToPlan(PlanRow plan, DateOnly today, int completedWorkouts)
    {
        var total = plan.EndDate.DayNumber - plan.StartDate.DayNumber + 1;
        var day = Math.Clamp(today.DayNumber - plan.StartDate.DayNumber + 1, 1, total);
        return new TrainerClientPlanResponse(plan.Id, plan.PlanName, plan.StartDate, plan.EndDate, day, total, completedWorkouts);
    }

    private sealed record ClientRow(int Id, string Name);

    private sealed record PlanRow(int Id, int ClientId, string PlanName, DateOnly StartDate, DateOnly EndDate);
}
