using System.ComponentModel.DataAnnotations;
using FitTrack.Api.Constants;

namespace FitTrack.Api.Dtos.Users;

public sealed class AdminUserFilter
{
    [StringLength(FieldLengths.Name, ErrorMessage = ValidationMessages.SearchLength)]
    public string? Search { get; init; }

    // One of AppRoles.All. The service rejects other values.
    public string? Role { get; init; }
}
