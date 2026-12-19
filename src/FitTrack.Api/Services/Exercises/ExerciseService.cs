using System.Globalization;
using FitTrack.Api.Constants;
using FitTrack.Api.Data;
using FitTrack.Api.Dtos.Common;
using FitTrack.Api.Dtos.Exercises;
using FitTrack.Api.Entities;
using FitTrack.Api.Exceptions;
using FitTrack.Api.Services.CurrentUser;
using FitTrack.Api.Services.Files;
using Microsoft.EntityFrameworkCore;

namespace FitTrack.Api.Services.Exercises;

public sealed class ExerciseService(
    FitTrackDbContext context,
    ICurrentUserService currentUser,
    IImageStorage imageStorage) : IExerciseService
{
    private bool IsAdmin => currentUser.IsInRole(AppRoles.Admin);

    // Catalog exercises are visible to everyone, a custom one only to its creator. Deleted ones to nobody.
    private IQueryable<Exercise> Visible()
    {
        var userId = currentUser.UserId;
        return context.Exercises.Where(exercise => !exercise.IsDeleted && (!exercise.IsCustom || exercise.CreatedById == userId));
    }

    public async Task<PagedResult<ExerciseResponse>> ListAsync(
        PagedRequest paging,
        ExerciseFilter filter,
        CancellationToken cancellationToken)
    {
        var query = Visible().AsNoTracking();

        var term = filter.Search?.Trim();
        if (!string.IsNullOrEmpty(term))
        {
            query = query.Where(exercise => exercise.Name.Contains(term));
        }

        if (filter.MuscleGroupId is { } muscleGroupId)
        {
            query = query.Where(exercise => exercise.MuscleGroupId == muscleGroupId);
        }

        if (filter.EquipmentTypeId is { } equipmentTypeId)
        {
            query = query.Where(exercise => exercise.EquipmentTypeId == equipmentTypeId);
        }

        // Newest first, so a new exercise appears on top of the list without a refresh.
        var page = await query.OrderByDescending(exercise => exercise.Id).ToRows().ToPagedResultAsync(paging, cancellationToken);
        var usages = await CountPlanUsagesAsync(page.Items.Select(row => row.Id).ToList(), cancellationToken);
        var userId = currentUser.UserId;
        var isAdmin = IsAdmin;

        return new PagedResult<ExerciseResponse>
        {
            Items = page.Items
                .Select(row => ExerciseMappings.ToResponse(row, usages.GetValueOrDefault(row.Id), userId, isAdmin))
                .ToList(),
            Page = page.Page,
            PageSize = page.PageSize,
            TotalCount = page.TotalCount,
        };
    }

    public Task<ExerciseResponse> GetAsync(int id, CancellationToken cancellationToken) =>
        ReadResponseAsync(id, cancellationToken);

    public async Task<ExerciseResponse> CreateAsync(ExerciseRequest request, CancellationToken cancellationToken)
    {
        await EnsureReferencesExistAsync(request, cancellationToken);
        await EnsureCatalogNameFreeAsync(request.Name, null, cancellationToken);

        var exercise = new Exercise
        {
            Name = request.Name,
            MuscleGroupId = request.MuscleGroupId,
            EquipmentTypeId = request.EquipmentTypeId,
            Description = request.Description,
            IsCustom = false,
        };
        context.Exercises.Add(exercise);
        await SaveAsync(exercise, cancellationToken);

        return await ReadResponseAsync(exercise.Id, cancellationToken);
    }

    public async Task<ExerciseResponse> UpdateAsync(int id, ExerciseRequest request, CancellationToken cancellationToken)
    {
        var exercise = await FindEditableAsync(id, cancellationToken);
        await EnsureReferencesExistAsync(request, cancellationToken);

        exercise.Name = request.Name;
        exercise.MuscleGroupId = request.MuscleGroupId;
        exercise.EquipmentTypeId = request.EquipmentTypeId;
        exercise.Description = request.Description;

        if (!exercise.IsCustom)
        {
            await EnsureCatalogNameFreeAsync(request.Name, exercise.Id, cancellationToken);
        }

        await SaveAsync(exercise, cancellationToken);
        return await ReadResponseAsync(id, cancellationToken);
    }

    public async Task DeleteAsync(int id, CancellationToken cancellationToken)
    {
        var exercise = await FindEditableAsync(id, cancellationToken);

        var usage = (await CountPlanUsagesAsync([id], cancellationToken)).GetValueOrDefault(id);
        if (usage > 0)
        {
            throw new ConflictException(string.Format(CultureInfo.InvariantCulture, ExerciseMessages.InUseFormat, usage));
        }

        // Soft delete: finished workouts and plans keep pointing at the exercise.
        exercise.IsDeleted = true;
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task<ExerciseResponse> SetImageAsync(int id, IFormFile file, CancellationToken cancellationToken)
    {
        var exercise = await FindEditableAsync(id, cancellationToken);

        var oldPath = exercise.ImagePath;
        var newPath = await imageStorage.SaveAsync(file, ImageConstants.ExercisesFolder, cancellationToken);
        exercise.ImagePath = newPath;
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            // The database still points at the old image, so the file just written would stay behind unused.
            imageStorage.DeleteUploaded(newPath);
            throw;
        }

        if (oldPath is not null)
        {
            imageStorage.DeleteUploaded(oldPath);
        }

        return await ReadResponseAsync(id, cancellationToken);
    }

    public async Task<StoredImage> GetImageAsync(int id, CancellationToken cancellationToken)
    {
        var imagePath = await Visible()
            .AsNoTracking()
            .Where(exercise => exercise.Id == id)
            .Select(exercise => new { exercise.ImagePath })
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException(ExerciseMessages.NotFound);

        if (imagePath.ImagePath is null)
        {
            throw new NotFoundException(ExerciseMessages.NoImage);
        }

        return await imageStorage.OpenAsync(imagePath.ImagePath, cancellationToken)
            ?? throw new NotFoundException(ExerciseMessages.NoImage);
    }

    private async Task<ExerciseResponse> ReadResponseAsync(int id, CancellationToken cancellationToken)
    {
        var row = await Visible().AsNoTracking().Where(exercise => exercise.Id == id).ToRows().SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException(ExerciseMessages.NotFound);
        var usage = (await CountPlanUsagesAsync([id], cancellationToken)).GetValueOrDefault(id);

        return ExerciseMappings.ToResponse(row, usage, currentUser.UserId, IsAdmin);
    }

    // A visible exercise the caller may change. An exercise the caller cannot see does not exist for them.
    private async Task<Exercise> FindEditableAsync(int id, CancellationToken cancellationToken)
    {
        var exercise = await Visible().SingleOrDefaultAsync(item => item.Id == id, cancellationToken)
            ?? throw new NotFoundException(ExerciseMessages.NotFound);

        if (!ExerciseMappings.CanEdit(exercise.IsCustom, exercise.CreatedById, currentUser.UserId, IsAdmin))
        {
            throw new ForbiddenException(ExerciseMessages.NotOwner);
        }

        return exercise;
    }

    // Exercise id -> number of not deleted plans that contain it, in one grouped query.
    private async Task<Dictionary<int, int>> CountPlanUsagesAsync(IReadOnlyCollection<int> ids, CancellationToken cancellationToken) =>
        await context.PlanExercises
            .Where(item => ids.Contains(item.ExerciseId) && !item.PlanWorkout.Plan.IsDeleted)
            .GroupBy(item => item.ExerciseId)
            .Select(group => new { group.Key, Count = group.Select(item => item.PlanWorkout.PlanId).Distinct().Count() })
            .ToDictionaryAsync(group => group.Key, group => group.Count, cancellationToken);

    private async Task EnsureReferencesExistAsync(ExerciseRequest request, CancellationToken cancellationToken)
    {
        var muscleGroupExists = await context.MuscleGroups.AnyAsync(item => item.Id == request.MuscleGroupId, cancellationToken);
        var equipmentTypeExists = await context.EquipmentTypes.AnyAsync(item => item.Id == request.EquipmentTypeId, cancellationToken);

        var errors = new Dictionary<string, string[]>();
        if (!muscleGroupExists)
        {
            errors[ExerciseMessages.MuscleGroupField] = [ExerciseMessages.MuscleGroupMissing];
        }

        if (!equipmentTypeExists)
        {
            errors[ExerciseMessages.EquipmentTypeField] = [ExerciseMessages.EquipmentTypeMissing];
        }

        if (errors.Count > 0)
        {
            throw new BusinessException(ErrorMessages.BadRequest, errors);
        }
    }

    // Catalog names are unique ignoring letter case. A deleted exercise gives its name back, which the
    // filtered unique index on the table allows too. Custom exercises have no uniqueness rule.
    private async Task EnsureCatalogNameFreeAsync(string name, int? ownId, CancellationToken cancellationToken)
    {
        var lowered = name.ToLowerInvariant();
        var taken = await context.Exercises.AnyAsync(
            exercise => !exercise.IsCustom
                && !exercise.IsDeleted
                && (ownId == null || exercise.Id != ownId)
                && exercise.Name.ToLower() == lowered,
            cancellationToken);

        if (taken)
        {
            throw DuplicateName();
        }
    }

    private async Task SaveAsync(Exercise exercise, CancellationToken cancellationToken)
    {
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException) when (!exercise.IsCustom)
        {
            // Two requests with the same new name can pass the check together. The unique index stops the second one.
            context.ChangeTracker.Clear();
            await EnsureCatalogNameFreeAsync(exercise.Name, exercise.Id == 0 ? null : exercise.Id, cancellationToken);
            throw;
        }
    }

    private static ConflictException DuplicateName() =>
        new(ExerciseMessages.DuplicateName, new Dictionary<string, string[]> { [ExerciseMessages.NameField] = [ExerciseMessages.DuplicateName] });
}
