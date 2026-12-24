using FitTrack.Api.Constants;
using FitTrack.Api.Dtos.Common;
using FitTrack.Api.Dtos.Workouts;
using FitTrack.Api.Services.Workouts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FitTrack.Api.Controllers;

// Only clients log workouts. The owner is always the user of the token.
[ApiController]
[Authorize(Roles = AppRoles.Client)]
[Route(ApiRoutes.Workouts)]
public sealed class WorkoutsController(IWorkoutService service) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<WorkoutResponse>> Start(StartWorkoutRequest request, CancellationToken cancellationToken) =>
        StatusCode(StatusCodes.Status201Created, await service.StartAsync(request, cancellationToken));

    [HttpGet("active")]
    public async Task<ActionResult<WorkoutResponse>> GetActive(CancellationToken cancellationToken)
    {
        var active = await service.GetActiveAsync(cancellationToken);
        return active is null ? NoContent() : active;
    }

    [HttpGet("history")]
    public async Task<ActionResult<PagedResult<WorkoutHistoryItemResponse>>> History(
        [FromQuery] PagedRequest paging,
        [FromQuery] WorkoutHistoryFilter filter,
        CancellationToken cancellationToken) =>
        await service.HistoryAsync(paging, filter, cancellationToken);

    [HttpGet("{id:int}")]
    public async Task<ActionResult<WorkoutResponse>> Get(int id, CancellationToken cancellationToken) =>
        await service.GetAsync(id, cancellationToken);

    [HttpPost("{id:int}/exercises")]
    public async Task<ActionResult<WorkoutResponse>> AddExercise(int id, AddWorkoutExerciseRequest request, CancellationToken cancellationToken) =>
        await service.AddExerciseAsync(id, request, cancellationToken);

    [HttpPut("{id:int}/exercises/{exerciseId:int}/swap")]
    public async Task<ActionResult<WorkoutResponse>> SwapExercise(int id, int exerciseId, SwapWorkoutExerciseRequest request, CancellationToken cancellationToken) =>
        await service.SwapExerciseAsync(id, exerciseId, request, cancellationToken);

    [HttpDelete("{id:int}/exercises/{exerciseId:int}")]
    public async Task<ActionResult<WorkoutResponse>> RemoveExercise(int id, int exerciseId, CancellationToken cancellationToken) =>
        await service.RemoveExerciseAsync(id, exerciseId, cancellationToken);

    [HttpPut("{id:int}/exercises/order")]
    public async Task<ActionResult<WorkoutResponse>> Reorder(int id, ReorderExercisesRequest request, CancellationToken cancellationToken) =>
        await service.ReorderExercisesAsync(id, request, cancellationToken);

    [HttpPost("{id:int}/exercises/{exerciseId:int}/sets")]
    public async Task<ActionResult<WorkoutResponse>> AddSet(int id, int exerciseId, WorkoutSetRequest request, CancellationToken cancellationToken) =>
        await service.AddSetAsync(id, exerciseId, request, cancellationToken);

    [HttpPut("{id:int}/exercises/{exerciseId:int}/sets/{setId:int}")]
    public async Task<ActionResult<WorkoutResponse>> UpdateSet(
        int id,
        int exerciseId,
        int setId,
        WorkoutSetRequest request,
        CancellationToken cancellationToken) =>
        await service.UpdateSetAsync(id, exerciseId, setId, request, cancellationToken);

    [HttpDelete("{id:int}/exercises/{exerciseId:int}/sets/{setId:int}")]
    public async Task<ActionResult<WorkoutResponse>> RemoveSet(int id, int exerciseId, int setId, CancellationToken cancellationToken) =>
        await service.RemoveSetAsync(id, exerciseId, setId, cancellationToken);

    [HttpPost("{id:int}/exercises/{exerciseId:int}/sets/{setId:int}/complete")]
    public async Task<ActionResult<WorkoutResponse>> CompleteSet(int id, int exerciseId, int setId, CancellationToken cancellationToken) =>
        await service.CompleteSetAsync(id, exerciseId, setId, cancellationToken);

    [HttpDelete("{id:int}/exercises/{exerciseId:int}/sets/{setId:int}/complete")]
    public async Task<ActionResult<WorkoutResponse>> UncompleteSet(int id, int exerciseId, int setId, CancellationToken cancellationToken) =>
        await service.UncompleteSetAsync(id, exerciseId, setId, cancellationToken);

    [HttpPost("{id:int}/finish")]
    public async Task<ActionResult<WorkoutResponse>> Finish(int id, FinishWorkoutRequest request, CancellationToken cancellationToken) =>
        await service.FinishAsync(id, request, cancellationToken);

    [HttpPut("{id:int}/end-time")]
    public async Task<ActionResult<WorkoutResponse>> UpdateEndTime(int id, UpdateWorkoutEndRequest request, CancellationToken cancellationToken) =>
        await service.UpdateEndTimeAsync(id, request, cancellationToken);

    [HttpPost("{id:int}/discard")]
    public async Task<ActionResult<WorkoutResponse>> Discard(int id, CancellationToken cancellationToken) =>
        await service.DiscardAsync(id, cancellationToken);
}
