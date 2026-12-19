using FitTrack.Api.Constants;
using FitTrack.Api.Services.Recommender;
using Microsoft.Extensions.Logging;

namespace FitTrack.Api.Tests;

public class MlRuntimeCheckTests
{
    [Fact]
    public void Run_TrainsPredictsReloadsAndComputesContributions()
    {
        var result = new MlRuntimeCheck().Run();

        var expected = MlRuntimeCheckConstants.Intercept
            + MlRuntimeCheckConstants.CaloriesWeight * MlRuntimeCheckConstants.ProbeCalories
            + MlRuntimeCheckConstants.WeightTrendWeight * MlRuntimeCheckConstants.ProbeWeightTrend
            + MlRuntimeCheckConstants.WorkoutsWeight * MlRuntimeCheckConstants.ProbeWorkouts;
        Assert.True(float.IsFinite(result.PredictedValue));
        Assert.InRange(result.PredictedValue, expected - 1f, expected + 1f);
        Assert.Equal(result.PredictedValue, result.ReloadedValue, MlRuntimeCheckConstants.PredictionTolerance);
        Assert.Equal(MlRuntimeCheckConstants.FeatureNames.Length, result.ContributionCount);
    }

    [Fact]
    public void Run_RemovesTemporaryModelFile()
    {
        var directory = Directory.CreateTempSubdirectory("fittrack-mlcheck-test-");
        try
        {
            new MlRuntimeCheck(directory.FullName).Run();

            Assert.Empty(directory.GetFiles());
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task Service_LogsOnePassLineWhenCheckSucceeds()
    {
        var logger = new CapturingLogger<MlRuntimeCheckService>();
        using var service = new MlRuntimeCheckService(new MlRuntimeCheck(), logger);

        await service.StartAsync(CancellationToken.None);
        await service.ExecuteTask!;
        await service.StopAsync(CancellationToken.None);

        var entry = Assert.Single(logger.Entries);
        Assert.Equal(LogLevel.Information, entry.Level);
        Assert.Contains("ML.NET runtime check passed", entry.Message);
    }

    [Fact]
    public async Task Service_LogsOneErrorAndDoesNotThrowWhenCheckFails()
    {
        var logger = new CapturingLogger<MlRuntimeCheckService>();
        using var service = new MlRuntimeCheckService(new FailingCheck(), logger);

        await service.StartAsync(CancellationToken.None);
        await service.ExecuteTask!;
        await service.StopAsync(CancellationToken.None);

        var entry = Assert.Single(logger.Entries);
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Contains("ML.NET runtime check FAILED", entry.Message);
        Assert.IsType<DllNotFoundException>(entry.Exception);
    }

    private sealed class FailingCheck : IMlRuntimeCheck
    {
        public MlRuntimeCheckResult Run() => throw new DllNotFoundException("native library missing");
    }

    private sealed class CapturingLogger<T> : ILogger<T>
    {
        public List<(LogLevel Level, string Message, Exception? Exception)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Entries.Add((logLevel, formatter(state, exception), exception));
    }
}
