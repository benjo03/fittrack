using FitTrack.Api.Constants;
using FitTrack.Api.Dtos.Exercises;
using FitTrack.Api.Entities;

namespace FitTrack.Api.Services.Exercises;

// One list row as read from the database, before the caller-specific fields are added.
public sealed record ExerciseRow(
    int Id,
    string Name,
    int MuscleGroupId,
    string MuscleGroupName,
    int EquipmentTypeId,
    string EquipmentTypeName,
    string? Description,
    string? ImagePath,
    bool IsCustom,
    int? CreatedById);

// Mapping only: it never queries.
public static class ExerciseMappings
{
    public static ExerciseResponse ToResponse(ExerciseRow row, int planUsageCount, int userId, bool isAdmin) => new(
        row.Id,
        row.Name,
        row.MuscleGroupId,
        row.MuscleGroupName,
        row.EquipmentTypeId,
        row.EquipmentTypeName,
        row.Description,
        ImageUrl(row.Id, row.ImagePath),
        row.IsCustom,
        CanEdit(row.IsCustom, row.CreatedById, userId, isAdmin),
        planUsageCount);

    // Catalog exercises belong to the Admin, a custom exercise only to the user who created it.
    public static bool CanEdit(bool isCustom, int? createdById, int userId, bool isAdmin) =>
        isCustom ? createdById == userId : isAdmin;

    // The file name changes with every upload, so the address changes and clients drop their cached bytes.
    private static string? ImageUrl(int id, string? imagePath) =>
        imagePath is null
            ? null
            : $"{ApiRoutes.Exercises}/{id}/{ImageConstants.ImageSuffix}?v={Path.GetFileNameWithoutExtension(imagePath)}";

    public static IQueryable<ExerciseRow> ToRows(this IQueryable<Exercise> query) =>
        query.Select(exercise => new ExerciseRow(
            exercise.Id,
            exercise.Name,
            exercise.MuscleGroupId,
            exercise.MuscleGroup.Name,
            exercise.EquipmentTypeId,
            exercise.EquipmentType.Name,
            exercise.Description,
            exercise.ImagePath,
            exercise.IsCustom,
            exercise.CreatedById));
}
