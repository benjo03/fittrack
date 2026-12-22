using FitTrack.Api.Options;
using FitTrack.Api.Services.Recommender;
using Microsoft.Extensions.Logging;
using MsOptions = Microsoft.Extensions.Options.Options;

namespace FitTrack.Api.Tests;

// The real ML.NET model on the committed training file: training, saving, loading, predicting and explaining.
public sealed class RecommenderModelTests : IDisposable
{
    private static readonly RecommenderFeatures Probe = new(true, 30, 182, 86, 2900, -0.3, 4);

    private readonly string _root = Path.Combine(Path.GetTempPath(), $"fittrack-model-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    private MaintenanceModel Create(CapturingLoggerProvider logs, string folder = "models") =>
        new(
            MsOptions.Create(new RecommenderOptions
            {
                ModelDirectory = Path.Combine(_root, folder),
                TrainingDataPath = "SeedData/Recommender/training-data.csv",
                Phase2MinDays = 14,
                WindowDays = 30,
            }),
            new LoggerFactory([logs]).CreateLogger<MaintenanceModel>());

    [Fact]
    public void The_first_use_trains_and_saves_and_the_next_start_loads()
    {
        var logs = new CapturingLoggerProvider();
        using var trained = Create(logs);
        var first = trained.Predict(Probe);
        using var loaded = Create(logs);
        var second = loaded.Predict(Probe);

        Assert.Equal(first.Maintenance, second.Maintenance, 3);
        Assert.Single(Directory.GetFiles(Path.Combine(_root, "models")));
        Assert.Single(logs.Entries, entry => entry.Message.StartsWith("Recommender model trained: RMSE", StringComparison.Ordinal));
        Assert.Single(logs.Entries, entry => entry.Message.StartsWith("Recommender model saved", StringComparison.Ordinal));
        Assert.Single(logs.Entries, entry => entry.Message.StartsWith("Recommender model loaded", StringComparison.Ordinal));
    }

    [Fact]
    public void A_model_file_that_cannot_be_loaded_is_trained_again_and_replaced()
    {
        var logs = new CapturingLoggerProvider();
        using var trained = Create(logs);
        var expected = trained.Predict(Probe).Maintenance;
        var path = Assert.Single(Directory.GetFiles(Path.Combine(_root, "models")));
        File.WriteAllText(path, "not a model");

        using var repaired = Create(logs);
        var fromRepaired = repaired.Predict(Probe).Maintenance;
        using var loaded = Create(logs);
        var fromLoaded = loaded.Predict(Probe).Maintenance;

        Assert.Equal(expected, fromRepaired, 3);
        Assert.Equal(expected, fromLoaded, 3);
        Assert.Single(logs.Entries, entry => entry.Level == LogLevel.Warning);
        Assert.Equal(2, logs.Entries.Count(entry => entry.Message.StartsWith("Recommender model trained", StringComparison.Ordinal)));
        Assert.Single(logs.Entries, entry => entry.Message.StartsWith("Recommender model loaded", StringComparison.Ordinal));
        Assert.Single(Directory.GetFiles(Path.Combine(_root, "models")));
    }

    [Fact]
    public void A_model_that_cannot_be_saved_stays_in_memory_and_is_not_trained_again()
    {
        var logs = new CapturingLoggerProvider();
        Directory.CreateDirectory(_root);
        // A file where the folder should be, so the folder cannot be created.
        File.WriteAllText(Path.Combine(_root, "blocked"), string.Empty);
        using var model = Create(logs, "blocked");

        var first = model.Predict(Probe).Maintenance;
        var second = model.Predict(Probe).Maintenance;

        Assert.Equal(first, second, 3);
        Assert.Single(logs.Entries, entry => entry.Message.StartsWith("Recommender model trained", StringComparison.Ordinal));
        Assert.Single(logs.Entries, entry => entry.Level == LogLevel.Warning);
    }

    [Fact]
    public void A_save_that_fails_for_any_reason_keeps_the_model()
    {
        var logs = new CapturingLoggerProvider();
        // A null character is refused with an ArgumentException, not with an I/O error.
        using var model = Create(logs, "bad\0folder");

        var maintenance = model.Predict(Probe).Maintenance;

        Assert.True(maintenance > 0);
        Assert.IsType<ArgumentException>(Assert.Single(logs.Entries, entry => entry.Level == LogLevel.Warning).Exception);
    }

    [Fact]
    public void The_same_training_file_gives_the_same_prediction()
    {
        var logs = new CapturingLoggerProvider();
        using var one = Create(logs, "one");
        using var two = Create(logs, "two");

        Assert.Equal(one.Predict(Probe).Maintenance, two.Predict(Probe).Maintenance, 3);
    }

    [Fact]
    public void Contributions_plus_bias_equal_the_prediction_and_every_signal_counts()
    {
        using var model = Create(new CapturingLoggerProvider());

        var estimate = model.Predict(Probe);

        Assert.Equal(estimate.Maintenance, estimate.Bias + estimate.Contributions.Values.Sum(), 1);
        Assert.Equal(Enum.GetValues<RecommenderFeature>().Length, estimate.Contributions.Count);
        Assert.All(estimate.Contributions.Values, value => Assert.True(Math.Abs(value) > 0.5, $"contribution {value}"));
    }

    [Theory]
    [InlineData(true, 30, 182, 86, 2900, -0.3, 4)]
    [InlineData(false, 45, 165, 62, 1900, 0.1, 2)]
    [InlineData(true, 22, 176, 72, 3100, 0.3, 5)]
    public void The_estimate_is_close_to_the_formula_of_the_training_data(
        bool male, int age, int height, double weight, double calories, double change, double workouts)
    {
        using var model = Create(new CapturingLoggerProvider());
        var formula = HarrisBenedictCalculator.Maintenance(
            male ? Api.Entities.Enums.Gender.Male : Api.Entities.Enums.Gender.Female, weight, height, age, (int)workouts);
        var expected = 0.6 * (calories - change * 7700 / 7) + 0.4 * formula;

        var estimate = model.Predict(new RecommenderFeatures(male, age, height, weight, calories, change, workouts));

        Assert.InRange(estimate.Maintenance, expected - 300, expected + 300);
    }

    [Fact]
    public async Task A_model_that_cannot_be_prepared_is_logged_and_does_not_stop_the_start()
    {
        var logs = new CapturingLoggerProvider();
        using var service = new MaintenanceModelStartupService(
            new ThrowingModel(),
            new LoggerFactory([logs]).CreateLogger<MaintenanceModelStartupService>());

        await service.StartAsync(CancellationToken.None);
        await service.ExecuteTask!;
        await service.StopAsync(CancellationToken.None);

        var entry = Assert.Single(logs.Entries);
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.IsType<DllNotFoundException>(entry.Exception);
    }

    private sealed class ThrowingModel : IMaintenanceModel
    {
        public void EnsureReady() => throw new DllNotFoundException("native library missing");

        public MaintenanceEstimate Predict(RecommenderFeatures features) => throw new DllNotFoundException("native library missing");
    }
}
