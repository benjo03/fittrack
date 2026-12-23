using System.ComponentModel.DataAnnotations;
using FitTrack.Api.Constants;

namespace FitTrack.Api.Dtos.Reports;

// Both dates are inclusive and are days of the UTC calendar.
public abstract class ReportPeriodRequest : IValidatableObject
{
    [Required(ErrorMessage = ReportMessages.FromRequired)]
    public DateOnly? From { get; init; }

    [Required(ErrorMessage = ReportMessages.ToRequired)]
    public DateOnly? To { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        var from = From!.Value;
        var to = To!.Value;
        if (from < ReportLimits.EarliestDate || from > ReportLimits.LatestDate)
        {
            yield return new ValidationResult(ReportMessages.DateOutOfRange, [nameof(From)]);
        }
        else if (to < ReportLimits.EarliestDate || to > ReportLimits.LatestDate)
        {
            yield return new ValidationResult(ReportMessages.DateOutOfRange, [nameof(To)]);
        }
        else if (to < from)
        {
            yield return new ValidationResult(ReportMessages.DateOrder, [nameof(To)]);
        }
        else if (to >= from.AddMonths(ReportLimits.MaxPeriodMonths))
        {
            yield return new ValidationResult(ReportMessages.PeriodTooLong, [nameof(To)]);
        }
    }
}
