using System.ComponentModel.DataAnnotations;
using FitTrack.Api.Constants;

namespace FitTrack.Api.Validation;

// The user must be at least MinAgeYears and at most MaxAgeYears years old today.
[AttributeUsage(AttributeTargets.Property)]
public sealed class AgeRangeAttribute : ValidationAttribute
{
    public AgeRangeAttribute()
        : base(ValidationMessages.BirthDate)
    {
    }

    public override bool IsValid(object? value)
    {
        if (value is not DateOnly birthDate)
        {
            return value is null;
        }

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        return birthDate <= today.AddYears(-ValidationRules.MinAgeYears)
            && birthDate >= today.AddYears(-ValidationRules.MaxAgeYears);
    }
}
