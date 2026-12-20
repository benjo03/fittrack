using FitTrack.Api.Constants;
using FitTrack.Api.Data;
using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;
using FitTrack.Api.Exceptions;

namespace FitTrack.Api.Services.Payments;

public sealed class ClientPlanStateMachine(FitTrackDbContext context) : IClientPlanStateMachine
{
    private const int DaysPerWeek = 7;

    // The one table of allowed changes and of who may make them. A trainer and a client must also own the plan.
    private static readonly IReadOnlyDictionary<(ClientPlanStatus From, ClientPlanStatus To), string[]> Allowed =
        new Dictionary<(ClientPlanStatus, ClientPlanStatus), string[]>
        {
            [(ClientPlanStatus.Pending, ClientPlanStatus.Confirmed)] = [AppRoles.Trainer],
            [(ClientPlanStatus.Pending, ClientPlanStatus.Cancelled)] = [AppRoles.Trainer, AppRoles.Client, AppRoles.Admin],
            [(ClientPlanStatus.Confirmed, ClientPlanStatus.Cancelled)] = [AppRoles.Trainer, AppRoles.Client, AppRoles.Admin],
            [(ClientPlanStatus.Confirmed, ClientPlanStatus.Completed)] = [AppRoles.Trainer, AppRoles.Client],
        };

    public void Apply(ClientPlan plan, ClientPlanStatus target, ClientPlanActor actor, string? reason)
    {
        var from = plan.Status;
        if (!Allowed.TryGetValue((from, target), out var roles))
        {
            throw new BusinessException(ClientPlanMessages.TransitionNotAllowed(from, target));
        }

        if (!roles.Contains(actor.Role) || !OwnsPlan(plan, actor))
        {
            throw new ForbiddenException(ClientPlanMessages.ActionForbidden);
        }

        var trimmedReason = reason?.Trim();
        if (target == ClientPlanStatus.Cancelled && string.IsNullOrEmpty(trimmedReason))
        {
            throw new BusinessException(
                ClientPlanMessages.ReasonRequired,
                new Dictionary<string, string[]> { [ClientPlanMessages.ReasonField] = [ClientPlanMessages.ReasonRequired] });
        }

        var now = DateTime.UtcNow;
        plan.Status = target;
        switch (target)
        {
            case ClientPlanStatus.Confirmed:
                var start = DateOnly.FromDateTime(now);
                plan.StartDate = start;
                // The last day of the plan: a plan of one week that starts today ends six days from today.
                plan.EndDate = start.AddDays((plan.Plan.DurationWeeks!.Value * DaysPerWeek) - 1);
                plan.ApprovedById = actor.UserId;
                plan.ApprovedAt = now;
                break;
            case ClientPlanStatus.Cancelled:
                plan.CancelledById = actor.UserId;
                plan.CancelledAt = now;
                plan.CancellationReason = trimmedReason;
                break;
            case ClientPlanStatus.Completed:
                plan.CompletedAt = now;
                break;
        }

        context.ClientPlanStatusChanges.Add(new ClientPlanStatusChange
        {
            ClientPlan = plan,
            FromStatus = from,
            ToStatus = target,
            ChangedById = actor.UserId,
            ChangedAt = now,
            Reason = trimmedReason,
        });
    }

    private static bool OwnsPlan(ClientPlan plan, ClientPlanActor actor) => actor.Role switch
    {
        AppRoles.Client => plan.ClientId == actor.UserId,
        AppRoles.Trainer => plan.Plan.TrainerId == actor.UserId,
        _ => true,
    };
}
