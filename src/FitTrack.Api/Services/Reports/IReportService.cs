using FitTrack.Api.Dtos.Common;
using FitTrack.Api.Dtos.Reports;

namespace FitTrack.Api.Services.Reports;

public interface IReportService
{
    Task<RevenueReportResponse> GetRevenueAsync(
        PagedRequest paging,
        RevenueReportRequest request,
        CancellationToken cancellationToken);

    Task<UserActivityReportResponse> GetUserActivityAsync(
        PagedRequest paging,
        UserActivityReportRequest request,
        CancellationToken cancellationToken);
}
