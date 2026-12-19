using FitTrack.Api.Constants;
using Microsoft.ML;
using Microsoft.ML.Data;
using Microsoft.ML.Trainers;

namespace FitTrack.Api.Services.Recommender;

// Proves that Microsoft.ML works in the current runtime: it trains a tiny regression on fixed in-memory rows, predicts,
// saves and reloads the model through a temporary file and computes the feature contributions. It never touches the
// real recommender model.
public sealed class MlRuntimeCheck(string? modelDirectory = null) : IMlRuntimeCheck
{
    public MlRuntimeCheckResult Run()
    {
        var context = new MLContext(MlRuntimeCheckConstants.RandomSeed);
        var data = context.Data.LoadFromEnumerable(BuildTrainingRows());

        var pipeline = context.Transforms
            .Concatenate(MlRuntimeCheckConstants.FeaturesColumn, MlRuntimeCheckConstants.FeatureNames)
            .Append(context.Regression.Trainers.Sdca(
                MlRuntimeCheckConstants.LabelColumn,
                MlRuntimeCheckConstants.FeaturesColumn,
                maximumNumberOfIterations: MlRuntimeCheckConstants.TrainingIterations));
        var model = pipeline.Fit(data);

        var probe = new CheckRow
        {
            Calories = MlRuntimeCheckConstants.ProbeCalories,
            WeightTrend = MlRuntimeCheckConstants.ProbeWeightTrend,
            Workouts = MlRuntimeCheckConstants.ProbeWorkouts,
        };
        var predicted = Predict(context, model, probe);

        var reloaded = SaveAndReload(context, model, data.Schema, modelDirectory ?? Path.GetTempPath());
        var reloadedValue = Predict(context, reloaded, probe);
        if (!float.IsFinite(predicted) || Math.Abs(predicted - reloadedValue) > MlRuntimeCheckConstants.PredictionTolerance)
        {
            throw new InvalidOperationException(
                $"ML.NET prediction {predicted} differs from the prediction {reloadedValue} of the reloaded model.");
        }

        var contributionCount = CountContributions(context, model, probe);
        return new MlRuntimeCheckResult(predicted, reloadedValue, contributionCount);
    }

    private static IEnumerable<CheckRow> BuildTrainingRows()
    {
        for (var index = 0; index < MlRuntimeCheckConstants.RowCount; index++)
        {
            var calories = 1f + index % 7;
            var weightTrend = 1f + index % 5;
            var workouts = 1f + index % 3;
            yield return new CheckRow
            {
                Calories = calories,
                WeightTrend = weightTrend,
                Workouts = workouts,
                Label = MlRuntimeCheckConstants.Intercept
                    + MlRuntimeCheckConstants.CaloriesWeight * calories
                    + MlRuntimeCheckConstants.WeightTrendWeight * weightTrend
                    + MlRuntimeCheckConstants.WorkoutsWeight * workouts,
            };
        }
    }

    private static float Predict(MLContext context, ITransformer model, CheckRow row)
    {
        using var engine = context.Model.CreatePredictionEngine<CheckRow, CheckPrediction>(model);
        return engine.Predict(row).Score;
    }

    private static ITransformer SaveAndReload(MLContext context, ITransformer model, DataViewSchema schema, string directory)
    {
        var path = Path.Combine(directory, $"fittrack-mlcheck-{Guid.NewGuid():N}.zip");
        try
        {
            context.Model.Save(model, schema, path);
            return context.Model.Load(path, out _);
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static int CountContributions(MLContext context, TransformerChain<RegressionPredictionTransformer<LinearRegressionModelParameters>> model, CheckRow probe)
    {
        var scored = model.Transform(context.Data.LoadFromEnumerable([probe]));
        var contributions = context.Transforms
            .CalculateFeatureContribution(model.LastTransformer, normalize: false)
            .Fit(scored)
            .Transform(scored);
        var rows = context.Data.CreateEnumerable<ContributionRow>(contributions, reuseRowObject: false).ToList();
        var values = rows.Single().FeatureContributions;
        if (values.Length != MlRuntimeCheckConstants.FeatureNames.Length || values.Any(value => !float.IsFinite(value)))
        {
            throw new InvalidOperationException("ML.NET returned invalid feature contributions.");
        }

        return values.Length;
    }

    private sealed class CheckRow
    {
        public float Calories { get; set; }
        public float WeightTrend { get; set; }
        public float Workouts { get; set; }
        public float Label { get; set; }
    }

    private sealed class CheckPrediction
    {
        public float Score { get; set; }
    }

    private sealed class ContributionRow
    {
        public float[] FeatureContributions { get; set; } = [];
    }
}
