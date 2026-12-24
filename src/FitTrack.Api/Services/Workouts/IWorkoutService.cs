using FitTrack.Api.Dtos.Common;
using FitTrack.Api.Dtos.Workouts;

namespace FitTrack.Api.Services.Workouts;

// Every method works on the workouts of the user of the token. A workout, exercise or set of another user does not
// exist for the caller (404).
public interface IWorkoutService
{
    Task<WorkoutResponse> StartAsync(StartWorkoutRequest request, CancellationToken cancellationToken);

    Task<WorkoutResponse?> GetActiveAsync(CancellationToken cancellationToken);

    // Completed workouts only, newest first.
    Task<PagedResult<WorkoutHistoryItemResponse>> HistoryAsync(PagedRequest paging, WorkoutHistoryFilter filter, CancellationToken cancellationToken);

    // A Completed workout of the caller; a workout in any other status does not exist here.
    Task<WorkoutResponse> GetAsync(int workoutId, CancellationToken cancellationToken);

    Task<WorkoutResponse> AddExerciseAsync(int workoutId, AddWorkoutExerciseRequest request, CancellationToken cancellationToken);

    // Replaces the exercise in place: same position, its logged sets are discarded, the new exercise starts empty.
    Task<WorkoutResponse> SwapExerciseAsync(int workoutId, int exerciseId, SwapWorkoutExerciseRequest request, CancellationToken cancellationToken);

    Task<WorkoutResponse> RemoveExerciseAsync(int workoutId, int exerciseId, CancellationToken cancellationToken);

    Task<WorkoutResponse> ReorderExercisesAsync(int workoutId, ReorderExercisesRequest request, CancellationToken cancellationToken);

    Task<WorkoutResponse> AddSetAsync(int workoutId, int exerciseId, WorkoutSetRequest request, CancellationToken cancellationToken);

    Task<WorkoutResponse> UpdateSetAsync(int workoutId, int exerciseId, int setId, WorkoutSetRequest request, CancellationToken cancellationToken);

    Task<WorkoutResponse> RemoveSetAsync(int workoutId, int exerciseId, int setId, CancellationToken cancellationToken);

    Task<WorkoutResponse> CompleteSetAsync(int workoutId, int exerciseId, int setId, CancellationToken cancellationToken);

    Task<WorkoutResponse> UncompleteSetAsync(int workoutId, int exerciseId, int setId, CancellationToken cancellationToken);

    Task<WorkoutResponse> FinishAsync(int workoutId, FinishWorkoutRequest request, CancellationToken cancellationToken);

    Task<WorkoutResponse> UpdateEndTimeAsync(int workoutId, UpdateWorkoutEndRequest request, CancellationToken cancellationToken);

    Task<WorkoutResponse> DiscardAsync(int workoutId, CancellationToken cancellationToken);
}
