using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;

namespace FitTrack.Api.Services.Payments;

// The only code that changes ClientPlan.Status. It does not save: the caller saves the change and its audit row
// together in its own transaction. Step 3.5 adds the other transitions.
public interface IClientPlanStateMachine
{
    void Apply(ClientPlan plan, ClientPlanStatus target, int changedById, string? reason);
}
