namespace FitTrack.Api.Dtos.Exercises;

// ImageUrl is a path on this API (never the image itself) and changes when the image is replaced.
// CanEdit tells the screen whether the caller may change or delete the exercise.
// PlanUsageCount is the number of plans that contain the exercise; delete is blocked while it is above zero.
public sealed record ExerciseResponse(
    int Id,
    string Name,
    int MuscleGroupId,
    string MuscleGroupName,
    int EquipmentTypeId,
    string EquipmentTypeName,
    string? Description,
    string? ImageUrl,
    bool IsCustom,
    bool CanEdit,
    int PlanUsageCount);
