using System.ComponentModel.DataAnnotations;
using FitTrack.Api.Constants;

namespace FitTrack.Api.Dtos.ClientPlans;

public sealed class CreateReviewRequest
{
    [Required(ErrorMessage = ClientPlanMessages.RatingRequired)]
    [Range(ReviewRatingLimits.Min, ReviewRatingLimits.Max, ErrorMessage = ClientPlanMessages.RatingRange)]
    public int? Rating { get; init; }

    [StringLength(FieldLengths.Comment, ErrorMessage = ClientPlanMessages.CommentLength)]
    public string? Comment { get; init; }
}
