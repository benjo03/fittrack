using FitTrack.Api.Dtos.Common;

namespace FitTrack.Api.Dtos.Reports;

public sealed class RevenueReportRequest : ReportPeriodRequest
{
    // Null means every trainer.
    public int? TrainerId { get; init; }
}

public sealed record RevenueReportRowResponse(
    int Year,
    int Month,
    string TrainerName,
    decimal Revenue,
    int SoldPlans);

// The totals cover every row of the report, not only the returned page.
public sealed record RevenueReportResponse(
    PagedResult<RevenueReportRowResponse> Rows,
    decimal TotalRevenue,
    int TotalSoldPlans,
    DateTime GeneratedAt);
