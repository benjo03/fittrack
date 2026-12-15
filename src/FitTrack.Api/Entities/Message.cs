namespace FitTrack.Api.Entities;

public class Message
{
    public int Id { get; set; }
    public int ClientPlanId { get; set; }
    public ClientPlan ClientPlan { get; set; } = null!;
    public int SenderId { get; set; }
    public User Sender { get; set; } = null!;
    public string Content { get; set; } = string.Empty;
    public DateTime SentAt { get; set; }
    public DateTime? ReadAt { get; set; }
}
