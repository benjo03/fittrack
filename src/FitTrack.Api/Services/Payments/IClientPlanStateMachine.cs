using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;

namespace FitTrack.Api.Services.Payments;

// Who asks for a status change: the id and role always come from the token.
public sealed record ClientPlanActor(int UserId, string Role);

// The only code that changes ClientPlan.Status. It checks the transition table, the role and the ownership of the
// actor and the reason, and it adds the audit row. It does not save: the caller saves the change together with
// the rows that belong to it. ClientPlan.Plan must be loaded when the actor is a trainer or the target is Confirmed.
public interface IClientPlanStateMachine
{
    void Apply(ClientPlan plan, ClientPlanStatus target, ClientPlanActor actor, string? reason);
}
