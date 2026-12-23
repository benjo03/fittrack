using System.Globalization;
using FitTrack.Api.Constants;
using FitTrack.Api.Data;
using FitTrack.Api.Dtos.ClientPlans;
using FitTrack.Api.Dtos.Common;
using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;
using FitTrack.Api.Exceptions;
using FitTrack.Api.Services.CurrentUser;
using FitTrack.Api.Services.Messaging;
using FitTrack.Api.Services.Notifications;
using FitTrack.Api.Services.Payments;
using FitTrack.Contracts.Messaging;
using Microsoft.EntityFrameworkCore;

namespace FitTrack.Api.Services.ClientPlans;

// Lists and every status change of a purchase. The acting user always comes from the token. A change is claimed
// first with a conditional save (ClientPlan.Status is a concurrency token), so of two requests that arrive together
// only one wins and the other gets 409. Money moves only after the claim, and inside the same database transaction.
public sealed partial class ClientPlanService(
    FitTrackDbContext context,
    ICurrentUserService currentUser,
    IPaymentService payments,
    IClientPlanStateMachine stateMachine,
    IEmailPublisher emailPublisher,
    INotificationService notifications,
    ILogger<ClientPlanService> logger) : IClientPlanService
{
    private ClientPlanActor Actor => new(currentUser.UserId, currentUser.Role ?? string.Empty);

    public Task<PagedResult<ClientPlanListItemResponse>> ListMineAsync(
        PagedRequest paging,
        ClientPlanFilter filter,
        CancellationToken cancellationToken)
    {
        var clientId = currentUser.UserId;
        return ListAsync(context.ClientPlans.Where(item => item.ClientId == clientId), paging, filter, cancellationToken);
    }

    // Only paid requests: an unpaid purchase is not a request to the trainer yet.
    public Task<PagedResult<ClientPlanListItemResponse>> ListRequestsAsync(
        PagedRequest paging,
        ClientPlanFilter filter,
        CancellationToken cancellationToken)
    {
        var trainerId = currentUser.UserId;
        var paid = PaymentQueries.PaidOrRefundedClientPlanIds(context);
        return ListAsync(
            context.ClientPlans.Where(item => item.Plan.TrainerId == trainerId && paid.Contains(item.Id)),
            paging,
            filter,
            cancellationToken);
    }

    public Task<PagedResult<ClientPlanListItemResponse>> ListAllAsync(
        PagedRequest paging,
        ClientPlanFilter filter,
        CancellationToken cancellationToken) =>
        ListAsync(context.ClientPlans, paging, filter, cancellationToken);

    public async Task<ClientPlanDetailsResponse> GetAsync(int id, CancellationToken cancellationToken)
    {
        var query = ApplyVisibility(context.ClientPlans.AsNoTracking().Where(item => item.Id == id), forActions: false);
        var row = await ToRows(query).SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException(ClientPlanMessages.NotFound);

        var history = await context.ClientPlanStatusChanges
            .AsNoTracking()
            .Where(change => change.ClientPlanId == id)
            .OrderBy(change => change.ChangedAt)
            .ThenBy(change => change.Id)
            .Select(change => new ClientPlanStatusChangeResponse(
                change.FromStatus,
                change.ToStatus,
                change.ChangedBy.FirstName + " " + change.ChangedBy.LastName,
                change.ChangedBy.Role.Name,
                change.ChangedAt,
                change.Reason))
            .ToListAsync(cancellationToken);

        var workouts = await LoadWorkoutsAsync(id, row.Status, cancellationToken);
        var review = await context.Reviews
            .AsNoTracking()
            .Where(item => item.ClientPlanId == id)
            .Select(item => new ClientPlanReviewResponse(item.Rating, item.Comment, item.CreatedAt))
            .SingleOrDefaultAsync(cancellationToken);

        return new ClientPlanDetailsResponse(
            row.Id,
            row.PlanName,
            row.TrainerName,
            row.ClientName,
            row.Status,
            row.IsPaid,
            row.Amount,
            row.Currency,
            row.RefundedAmount,
            row.StartDate,
            row.EndDate,
            row.CreatedAt,
            row.CancellationReason,
            history,
            workouts,
            review);
    }

    // Only the owning client sees the workouts, and only while the plan is Confirmed: that is when a workout can be
    // started from them. For everyone else (trainer, admin, other statuses) the list is empty.
    private async Task<IReadOnlyList<ClientPlanWorkoutResponse>> LoadWorkoutsAsync(
        int clientPlanId,
        ClientPlanStatus status,
        CancellationToken cancellationToken)
    {
        if (status != ClientPlanStatus.Confirmed || !currentUser.IsInRole(AppRoles.Client))
        {
            return [];
        }

        var userId = currentUser.UserId;
        return await context.ClientPlans
            .AsNoTracking()
            .Where(item => item.Id == clientPlanId && item.ClientId == userId && item.PersonalPlan != null)
            .SelectMany(item => item.PersonalPlan!.Workouts)
            .OrderBy(workout => workout.Order)
            .Select(workout => new ClientPlanWorkoutResponse(workout.Id, workout.Name, workout.Exercises.Count))
            .ToListAsync(cancellationToken);
    }

    private async Task<PagedResult<ClientPlanListItemResponse>> ListAsync(
        IQueryable<ClientPlan> source,
        PagedRequest paging,
        ClientPlanFilter filter,
        CancellationToken cancellationToken)
    {
        var query = source.AsNoTracking();

        if (filter.Status is { } status)
        {
            query = query.Where(item => item.Status == status);
        }

        var term = filter.Search?.Trim();
        if (!string.IsNullOrEmpty(term))
        {
            query = query.Where(item =>
                item.Plan.Name.Contains(term)
                || item.Client.FirstName.Contains(term)
                || item.Client.LastName.Contains(term)
                || item.Plan.Trainer!.FirstName.Contains(term)
                || item.Plan.Trainer!.LastName.Contains(term));
        }

        // The newest request first, so a new one appears on top without a refresh.
        var page = await ToRows(query.OrderByDescending(item => item.CreatedAt).ThenByDescending(item => item.Id))
            .ToPagedResultAsync(paging, cancellationToken);

        return new PagedResult<ClientPlanListItemResponse>
        {
            Items = page.Items.Select(row => row.ToListItem()).ToList(),
            Page = page.Page,
            PageSize = page.PageSize,
            TotalCount = page.TotalCount,
        };
    }

    // Every purchase has exactly one payment row, so the join is one to one.
    private IQueryable<ClientPlanRow> ToRows(IQueryable<ClientPlan> query) =>
        from item in query
        join payment in context.Payments on item.Id equals payment.ClientPlanId
        select new ClientPlanRow(
            item.Id,
            item.Plan.Name,
            item.Plan.Trainer!.FirstName + " " + item.Plan.Trainer!.LastName,
            item.Client.FirstName + " " + item.Client.LastName,
            item.Status,
            payment.Status == PaymentStatus.Completed,
            payment.Amount,
            payment.Currency,
            payment.RefundedAmount,
            item.StartDate,
            item.EndDate,
            item.CreatedAt,
            item.CancellationReason);

    // Others never learn that a purchase exists. For reading, a trainer sees only paid requests; for actions the
    // owner trainer finds the purchase too, so an unpaid one gets a clear refusal instead of "not found".
    private IQueryable<ClientPlan> ApplyVisibility(IQueryable<ClientPlan> query, bool forActions)
    {
        var userId = currentUser.UserId;
        if (currentUser.IsInRole(AppRoles.Admin))
        {
            return query;
        }

        if (currentUser.IsInRole(AppRoles.Trainer))
        {
            var paid = PaymentQueries.PaidOrRefundedClientPlanIds(context);
            return forActions
                ? query.Where(item => item.Plan.TrainerId == userId)
                : query.Where(item => item.Plan.TrainerId == userId && paid.Contains(item.Id));
        }

        return query.Where(item => item.ClientId == userId);
    }

    private sealed record ClientPlanRow(
        int Id,
        string PlanName,
        string TrainerName,
        string ClientName,
        ClientPlanStatus Status,
        bool IsPaid,
        decimal Amount,
        string Currency,
        decimal RefundedAmount,
        DateOnly? StartDate,
        DateOnly? EndDate,
        DateTime CreatedAt,
        string? CancellationReason)
    {
        public ClientPlanListItemResponse ToListItem() => new(
            Id, PlanName, TrainerName, ClientName, Status, IsPaid, Amount, Currency, RefundedAmount, StartDate, EndDate, CreatedAt);
    }
}
