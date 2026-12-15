namespace FitTrack.Api.Entities;

public class Plan
{
    public int Id { get; set; }
    public int TrainerId { get; set; }
    public User Trainer { get; set; } = null!;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int SplitTypeId { get; set; }
    public SplitType SplitType { get; set; } = null!;
    public int DurationWeeks { get; set; }
    public decimal Price { get; set; }
    public string? ImagePath { get; set; }
    public bool IsTemplate { get; set; }
    public int? SourcePlanId { get; set; }
    public Plan? SourcePlan { get; set; }
    public bool IsPublished { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime CreatedAt { get; set; }
    public ICollection<PlanWorkout> Workouts { get; set; } = new List<PlanWorkout>();
}
