using FitTrack.Api.Constants;
using FitTrack.Api.Data;
using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;
using FitTrack.Api.Exceptions;

namespace FitTrack.Api.Services.Payments;

public sealed class ClientPlanStateMachine(FitTrackDbContext context) : IClientPlanStateMachine
{
    private static readonly IReadOnlyDictionary<ClientPlanStatus, ClientPlanStatus[]> Allowed =
        new Dictionary<ClientPlanStatus, ClientPlanStatus[]>
        {
            [ClientPlanStatus.Pending] = [ClientPlanStatus.Cancelled],
        };

    public void Apply(ClientPlan plan, ClientPlanStatus target, int changedById, string? reason)
    {
        var from = plan.Status;
        if (!Allowed.TryGetValue(from, out var targets) || !targets.Contains(target))
        {
            throw new BusinessException(string.Format(PaymentMessages.TransitionNotAllowedFormat, from, target));
        }

        var now = DateTime.UtcNow;
        plan.Status = target;
        if (target == ClientPlanStatus.Cancelled)
        {
            plan.CancelledById = changedById;
            plan.CancelledAt = now;
            plan.CancellationReason = reason;
        }

        context.ClientPlanStatusChanges.Add(new ClientPlanStatusChange
        {
            ClientPlan = plan,
            FromStatus = from,
            ToStatus = target,
            ChangedById = changedById,
            ChangedAt = now,
            Reason = reason,
        });
    }
}
