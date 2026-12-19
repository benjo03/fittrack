using System.ComponentModel.DataAnnotations;
using FitTrack.Api.Constants;

namespace FitTrack.Api.Dtos.ReferenceData;

public sealed class ReferenceDataRequest
{
    private string _name = string.Empty;

    // Trimmed on binding, so a name of spaces is empty and "Noge " equals "Noge".
    [Required(ErrorMessage = ValidationMessages.ReferenceNameRequired)]
    [StringLength(FieldLengths.Name, ErrorMessage = ValidationMessages.ReferenceNameLength)]
    public string Name
    {
        get => _name;
        init => _name = value?.Trim() ?? string.Empty;
    }
}
