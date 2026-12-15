namespace FitTrack.Api.Entities;

public class HealthLog
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    public DateOnly Date { get; set; }
    public decimal WeightKg { get; set; }
    public int CaloriesKcal { get; set; }
}
