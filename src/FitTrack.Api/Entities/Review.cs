namespace FitTrack.Api.Entities;

public class Review
{
    public int Id { get; set; }
    public int ClientPlanId { get; set; }
    public ClientPlan ClientPlan { get; set; } = null!;
    public int Rating { get; set; }
    public string? Comment { get; set; }
    public DateTime CreatedAt { get; set; }
}
