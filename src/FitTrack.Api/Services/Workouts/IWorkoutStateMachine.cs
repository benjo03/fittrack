using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;

namespace FitTrack.Api.Services.Workouts;

// The only code that changes WorkoutLog.Status. It checks the transition table and the owner, validates the end
// time of a finished workout and adds the audit row. It does not save: the caller saves the change.
// `now` is the server UTC time, `endedAt` the end time asked for (null means now) and `lastSetCompletedAt` the
// latest CompletedAt of the workout's sets (null when there is none).
public interface IWorkoutStateMachine
{
    void Apply(WorkoutLog log, WorkoutLogStatus target, int actorUserId, DateTime now, DateTime? endedAt, DateTime? lastSetCompletedAt);
}
