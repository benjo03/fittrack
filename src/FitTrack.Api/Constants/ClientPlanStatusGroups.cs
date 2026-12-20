using FitTrack.Api.Entities.Enums;

namespace FitTrack.Api.Constants;

public static class ClientPlanStatusGroups
{
    // A purchase that still binds the plan: it is waiting for the trainer or running.
    public static readonly IReadOnlyList<ClientPlanStatus> Active = [ClientPlanStatus.Pending, ClientPlanStatus.Confirmed];
}
