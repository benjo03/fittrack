using FitTrack.Api.Entities.Enums;

namespace FitTrack.Api.Entities;

public class User
{
    public int Id { get; set; }
    public string Username { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string PasswordSalt { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public int RoleId { get; set; }
    public Role Role { get; set; } = null!;
    public Gender? Gender { get; set; }
    public DateOnly? DateOfBirth { get; set; }
    public int? HeightCm { get; set; }
    public string? Bio { get; set; }
    public string? ProfileImagePath { get; set; }
    public int TokenVersion { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
}
