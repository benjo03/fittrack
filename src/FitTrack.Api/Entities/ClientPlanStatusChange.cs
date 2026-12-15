using FitTrack.Api.Entities.Enums;

namespace FitTrack.Api.Entities;

public class ClientPlanStatusChange
{
    public int Id { get; set; }
    public int ClientPlanId { get; set; }
    public ClientPlan ClientPlan { get; set; } = null!;
    public ClientPlanStatus FromStatus { get; set; }
    public ClientPlanStatus ToStatus { get; set; }
    public int ChangedById { get; set; }
    public User ChangedBy { get; set; } = null!;
    public DateTime ChangedAt { get; set; }
    public string? Reason { get; set; }
}
