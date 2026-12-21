using FitTrack.Api.Dtos.Common;
using FitTrack.Api.Dtos.Exercises;
using FitTrack.Api.Services.Files;

namespace FitTrack.Api.Services.Exercises;

public interface IExerciseService
{
    Task<PagedResult<ExerciseResponse>> ListAsync(PagedRequest paging, ExerciseFilter filter, CancellationToken cancellationToken);

    Task<ExerciseResponse> GetAsync(int id, CancellationToken cancellationToken);

    // Creates a catalog exercise (Admin).
    Task<ExerciseResponse> CreateAsync(ExerciseRequest request, CancellationToken cancellationToken);

    // Creates a custom exercise of the caller (Client). It is visible only to its creator.
    Task<ExerciseResponse> CreateCustomAsync(ExerciseRequest request, CancellationToken cancellationToken);

    Task<ExerciseResponse> UpdateAsync(int id, ExerciseRequest request, CancellationToken cancellationToken);

    Task DeleteAsync(int id, CancellationToken cancellationToken);

    Task<ExerciseResponse> SetImageAsync(int id, IFormFile file, CancellationToken cancellationToken);

    Task<StoredImage> GetImageAsync(int id, CancellationToken cancellationToken);
}
