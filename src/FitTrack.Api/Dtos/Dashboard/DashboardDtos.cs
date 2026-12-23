using System.ComponentModel.DataAnnotations;
using FitTrack.Api.Constants;

namespace FitTrack.Api.Dtos.Dashboard;

public sealed class DashboardRequest
{
    // The period of the monthly revenue and the top trainers. The totals are always all-time.
    [AllowedValues(
        DashboardConstants.ShortPeriodMonths,
        DashboardConstants.DefaultPeriodMonths,
        DashboardConstants.LongPeriodMonths,
        ErrorMessage = DashboardMessages.Period)]
    public int Months { get; init; } = DashboardConstants.DefaultPeriodMonths;

    // Skips the cached answer and caches the fresh one.
    public bool Refresh { get; init; }
}

public sealed record DashboardResponse(
    decimal TotalRevenue,
    int ActivePlans,
    int Trainers,
    int Clients,
    IReadOnlyList<MonthlyRevenueResponse> MonthlyRevenue,
    IReadOnlyList<TopTrainerResponse> TopTrainers,
    DateTime GeneratedAt);

public sealed record MonthlyRevenueResponse(int Year, int Month, decimal Revenue);

public sealed record TopTrainerResponse(string TrainerName, decimal Revenue, int SoldPlans);
