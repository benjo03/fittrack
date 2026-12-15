using FitTrack.Api.Entities.Enums;

namespace FitTrack.Api.Entities;

public class ClientPlan
{
    public int Id { get; set; }
    public int ClientId { get; set; }
    public User Client { get; set; } = null!;
    public int PlanId { get; set; }
    public Plan Plan { get; set; } = null!;
    public int? PersonalPlanId { get; set; }
    public Plan? PersonalPlan { get; set; }
    public ClientPlanStatus Status { get; set; }
    public DateOnly? StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public string? CancellationReason { get; set; }
    public int? CancelledById { get; set; }
    public User? CancelledBy { get; set; }
    public DateTime? CancelledAt { get; set; }
    public int? ApprovedById { get; set; }
    public User? ApprovedBy { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public DateTime CreatedAt { get; set; }
}
