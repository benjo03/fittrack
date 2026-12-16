using FitTrack.Api.Dtos.Users;

namespace FitTrack.Api.Dtos.Auth;

public sealed record AuthResponse(string Token, DateTime ExpiresAtUtc, UserResponse User);
