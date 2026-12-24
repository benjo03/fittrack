using System.Net;
using System.Text.Json;
using FitTrack.Api.Constants;
using FitTrack.Api.Entities.Enums;
using Microsoft.EntityFrameworkCore;

namespace FitTrack.Api.Tests;

public sealed partial class WorkoutTests
{
    private static object UnilateralBody(int? left = 8, int? right = 7, decimal weight = 20m, int? reps = null) =>
        new { setType = nameof(SetType.Normal), weightKg = weight, reps, isUnilateral = true, repsLeft = left, repsRight = right, rir = (int?)null };

    private static object NormalBody(int? reps = 10, int? left = null, int? right = null) =>
        new { setType = nameof(SetType.Normal), weightKg = 20m, reps, isUnilateral = false, repsLeft = left, repsRight = right, rir = (int?)null };

    private static JsonElement FirstSet(JsonElement workout) => workout.GetProperty("exercises")[0].GetProperty("sets")[0];

    private static async Task AssertFieldErrorsAsync(HttpResponseMessage response, params (string Field, string Message)[] expected)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await response.ReadJsonAsync()).GetProperty("errors");
        Assert.Equal(expected.Length, errors.EnumerateObject().Count());
        foreach (var (field, message) in expected)
        {
            Assert.Equal(message, errors.GetProperty(field)[0].GetString());
        }
    }

    [Fact]
    public async Task A_set_changed_to_unilateral_and_back_clears_the_other_fields()
    {
        await using var session = await StartAsync();
        var id = await StartIdAsync(session);
        var (exerciseId, setId) = await AddExerciseWithSetAsync(session, id, session.ExerciseIds[0]);
        var path = $"{ApiRoutes.Workouts}/{id}/exercises/{exerciseId}/sets/{setId}";

        using var toUnilateral = await SendAsync(session, HttpMethod.Put, path, body: UnilateralBody(8, 7));
        var set = FirstSet(await toUnilateral.ReadJsonAsync());
        Assert.True(set.GetProperty("isUnilateral").GetBoolean());
        Assert.Equal(8, set.GetProperty("repsLeft").GetInt32());
        Assert.Equal(7, set.GetProperty("repsRight").GetInt32());
        Assert.Equal(JsonValueKind.Null, set.GetProperty("reps").ValueKind);
        await session.App.WithDbAsync(async context =>
        {
            var stored = await context.WorkoutSets.SingleAsync();
            Assert.Equal((true, (int?)null, (int?)8, (int?)7), (stored.IsUnilateral, stored.Reps, stored.RepsLeft, stored.RepsRight));
        });

        using var back = await SendAsync(session, HttpMethod.Put, path, body: NormalBody(9));
        set = FirstSet(await back.ReadJsonAsync());
        Assert.False(set.GetProperty("isUnilateral").GetBoolean());
        Assert.Equal(9, set.GetProperty("reps").GetInt32());
        Assert.Equal(JsonValueKind.Null, set.GetProperty("repsLeft").ValueKind);
        Assert.Equal(JsonValueKind.Null, set.GetProperty("repsRight").ValueKind);
        await session.App.WithDbAsync(async context =>
        {
            var stored = await context.WorkoutSets.SingleAsync();
            Assert.Equal((false, (int?)9, (int?)null, (int?)null), (stored.IsUnilateral, stored.Reps, stored.RepsLeft, stored.RepsRight));
        });
    }

    [Fact]
    public async Task Zero_missing_and_misplaced_reps_are_refused_with_field_messages_on_add_and_edit()
    {
        await using var session = await StartAsync();
        var id = await StartIdAsync(session);
        var (exerciseId, setId) = await AddExerciseWithSetAsync(session, id, session.ExerciseIds[0]);
        var sets = $"{ApiRoutes.Workouts}/{id}/exercises/{exerciseId}/sets";

        foreach (var (method, path) in new[] { (HttpMethod.Post, sets), (HttpMethod.Put, $"{sets}/{setId}") })
        {
            using var zeroReps = await SendAsync(session, method, path, body: NormalBody(0));
            await AssertFieldErrorsAsync(zeroReps, ("reps", WorkoutMessages.Reps));

            using var noReps = await SendAsync(session, method, path, body: NormalBody(null));
            await AssertFieldErrorsAsync(noReps, ("reps", WorkoutMessages.Reps));

            using var zeroSides = await SendAsync(session, method, path, body: UnilateralBody(0, 0));
            await AssertFieldErrorsAsync(zeroSides, ("repsLeft", WorkoutMessages.RepsLeft), ("repsRight", WorkoutMessages.RepsRight));

            using var tooMany = await SendAsync(session, method, path, body: UnilateralBody(101, 7));
            await AssertFieldErrorsAsync(tooMany, ("repsLeft", WorkoutMessages.RepsLeft));

            using var noSides = await SendAsync(session, method, path, body: UnilateralBody(null, null));
            await AssertFieldErrorsAsync(noSides, ("repsLeft", WorkoutMessages.RepsLeft), ("repsRight", WorkoutMessages.RepsRight));

            using var repsOnUnilateral = await SendAsync(session, method, path, body: UnilateralBody(reps: 8));
            await AssertFieldErrorsAsync(repsOnUnilateral, ("reps", WorkoutMessages.RepsNotForUnilateral));

            using var sidesOnNormal = await SendAsync(session, method, path, body: NormalBody(8, 8, 8));
            await AssertFieldErrorsAsync(
                sidesOnNormal,
                ("repsLeft", WorkoutMessages.SidesOnlyForUnilateral),
                ("repsRight", WorkoutMessages.SidesOnlyForUnilateral));
        }

        await session.App.WithDbAsync(async context => Assert.Equal(8, (await context.WorkoutSets.SingleAsync()).Reps));
    }

    [Fact]
    public async Task Volume_in_the_details_and_the_history_counts_both_sides()
    {
        await using var session = await StartAsync();
        var id = await StartIdAsync(session);
        var (exerciseId, setId) = await AddExerciseWithSetAsync(session, id, session.ExerciseIds[0]);
        var sets = $"{ApiRoutes.Workouts}/{id}/exercises/{exerciseId}/sets";
        using var normal = await SendAsync(session, HttpMethod.Put, $"{sets}/{setId}", body: NormalBody(10));
        using var added = await SendAsync(session, HttpMethod.Post, sets, body: UnilateralBody(8, 7));
        var unilateralId = (await added.ReadJsonAsync()).GetProperty("exercises")[0].GetProperty("sets")[1].GetProperty("id").GetInt32();
        foreach (var completed in new[] { setId, unilateralId })
        {
            using var done = await SendAsync(session, HttpMethod.Post, $"{sets}/{completed}/complete");
            Assert.Equal(HttpStatusCode.OK, done.StatusCode);
        }

        using var finished = await SendAsync(session, HttpMethod.Post, $"{ApiRoutes.Workouts}/{id}/finish", body: new { });
        Assert.Equal(HttpStatusCode.OK, finished.StatusCode);

        using var details = await SendAsync(session, HttpMethod.Get, $"{ApiRoutes.Workouts}/{id}");
        Assert.Equal(200m + 300m, (await details.ReadJsonAsync()).GetProperty("volumeKg").GetDecimal());
        using var history = await SendAsync(session, HttpMethod.Get, $"{ApiRoutes.Workouts}/history");
        Assert.Equal(500m, (await history.ReadJsonAsync()).GetProperty("items")[0].GetProperty("volumeKg").GetDecimal());
    }
}
