using System.ComponentModel.DataAnnotations;
using FitTrack.Api.Constants;
using FitTrack.Api.Dtos.Common;

namespace FitTrack.Api.Dtos.Reports;

public sealed class UserActivityReportRequest : ReportPeriodRequest
{
    [StringLength(FieldLengths.Name, ErrorMessage = ValidationMessages.SearchLength)]
    public string? Search { get; init; }
}

public sealed record UserActivityRowResponse(
    string ClientName,
    string Username,
    bool IsActive,
    int CompletedWorkouts,
    int HealthLogs,
    int PlansInPeriod);

// The totals cover every client of the report, not only the returned page.
public sealed record UserActivityReportResponse(
    PagedResult<UserActivityRowResponse> Rows,
    int TotalCompletedWorkouts,
    int TotalHealthLogs,
    int TotalPlansInPeriod,
    DateTime GeneratedAt);
