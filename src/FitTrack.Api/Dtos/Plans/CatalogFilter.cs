using System.ComponentModel.DataAnnotations;
using FitTrack.Api.Constants;

namespace FitTrack.Api.Dtos.Plans;

public sealed class CatalogFilter : IValidatableObject
{
    [StringLength(FieldLengths.Name, ErrorMessage = ValidationMessages.SearchLength)]
    public string? Search { get; init; }

    public int? SplitTypeId { get; init; }

    public int? TrainerId { get; init; }

    public int? MinWeeks { get; init; }

    public int? MaxWeeks { get; init; }

    public decimal? MinPrice { get; init; }

    public decimal? MaxPrice { get; init; }

    public PlanSort Sort { get; init; } = PlanSort.Newest;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (MinWeeks > MaxWeeks)
        {
            yield return new ValidationResult(PlanMessages.WeeksRange, [nameof(MinWeeks)]);
        }

        if (MinPrice > MaxPrice)
        {
            yield return new ValidationResult(PlanMessages.PriceRange, [nameof(MinPrice)]);
        }
    }
}
