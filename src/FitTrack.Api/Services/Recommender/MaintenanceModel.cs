using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using FitTrack.Api.Constants;
using FitTrack.Api.Options;
using Microsoft.Extensions.Options;
using Microsoft.ML;
using Microsoft.ML.Data;
using Microsoft.ML.Trainers;

namespace FitTrack.Api.Services.Recommender;

// The ML.NET regression of maintenance calories. A PredictionEngine is not thread safe, so one lock guards both
// the preparation and every prediction.
public sealed class MaintenanceModel(IOptions<RecommenderOptions> options, ILogger<MaintenanceModel> logger)
    : IMaintenanceModel, IDisposable
{
    private const string FeaturesColumn = "Features";

    // Part of the model file name: change it when the steps of the pipeline change.
    private const string PipelineVersion = "sdca-meanvariance-v1";
    private const int TrainerThreads = 1;

    private static readonly string[] FeatureColumns =
    [
        nameof(ModelRow.Gender), nameof(ModelRow.Age), nameof(ModelRow.Height), nameof(ModelRow.Weight),
        nameof(ModelRow.Calories), nameof(ModelRow.WeightChange), nameof(ModelRow.Workouts),
    ];

    private readonly Lock _gate = new();
    private PredictionEngine<ModelRow, ModelOutput>? _engine;
    private double _bias;

    public void EnsureReady()
    {
        lock (_gate)
        {
            Prepare();
        }
    }

    public MaintenanceEstimate Predict(RecommenderFeatures features)
    {
        lock (_gate)
        {
            var output = Prepare().Predict(new ModelRow
            {
                Gender = features.IsMale ? 1 : 0,
                Age = features.Age,
                Height = features.HeightCm,
                Weight = (float)features.WeightKg,
                Calories = (float)features.AverageCalories,
                WeightChange = (float)features.WeeklyWeightChangeKg,
                Workouts = (float)features.WorkoutsPerWeek,
            });
            var contributions = Enum.GetValues<RecommenderFeature>()
                .ToDictionary(feature => feature, feature => (double)output.FeatureContributions[(int)feature]);
            return new MaintenanceEstimate(output.Score, _bias, contributions);
        }
    }

    public void Dispose() => _engine?.Dispose();

    private PredictionEngine<ModelRow, ModelOutput> Prepare()
    {
        if (_engine is not null)
        {
            return _engine;
        }

        var settings = options.Value;
        var dataPath = Path.Combine(AppContext.BaseDirectory, settings.TrainingDataPath);
        var modelPath = Path.Combine(settings.ModelDirectory, ModelFileName(dataPath));
        var context = new MLContext(RecommenderConstants.RandomSeed);
        var data = context.Data.LoadFromTextFile<ModelRow>(dataPath, separatorChar: ',', hasHeader: true);

        var model = TryLoad(context, modelPath);
        if (model is null)
        {
            model = Train(context, data);
            TrySave(context, model, data.Schema, modelPath);
        }

        var predictor = (ISingleFeaturePredictionTransformer<ICalculateFeatureContribution>)((IEnumerable<ITransformer>)model).Last();
        _bias = ((LinearRegressionModelParameters)predictor.Model).Bias;
        var sample = model.Transform(context.Data.TakeRows(data, 1));
        var contributions = context.Transforms
            .CalculateFeatureContribution(
                predictor,
                numberOfPositiveContributions: FeatureColumns.Length,
                numberOfNegativeContributions: FeatureColumns.Length,
                normalize: false)
            .Fit(sample);
        _engine = context.Model.CreatePredictionEngine<ModelRow, ModelOutput>(new TransformerChain<ITransformer>(model, contributions));
        return _engine;
    }

    // The metrics come from a fit on 80% of the rows; the saved model is then fitted on all of them.
    private ITransformer Train(MLContext context, IDataView data)
    {
        var trainer = context.Regression.Trainers.Sdca(new SdcaRegressionTrainer.Options
        {
            LabelColumnName = nameof(ModelRow.Label),
            FeatureColumnName = FeaturesColumn,
            MaximumNumberOfIterations = RecommenderConstants.TrainingIterations,
            L2Regularization = RecommenderConstants.L2Regularization,
            NumberOfThreads = TrainerThreads,
        });
        var pipeline = context.Transforms.Concatenate(FeaturesColumn, FeatureColumns)
            .Append(context.Transforms.NormalizeMeanVariance(FeaturesColumn, fixZero: false))
            .Append(trainer);

        var split = context.Data.TrainTestSplit(data, RecommenderConstants.TestFraction, seed: RecommenderConstants.RandomSeed);
        var metrics = context.Regression.Evaluate(
            pipeline.Fit(split.TrainSet).Transform(split.TestSet),
            labelColumnName: nameof(ModelRow.Label));
        logger.LogInformation(
            "Recommender model trained: RMSE {Rmse} kcal, R² {RSquared} on the held-out 20%",
            metrics.RootMeanSquaredError.ToString("F1", CultureInfo.InvariantCulture),
            metrics.RSquared.ToString("F4", CultureInfo.InvariantCulture));

        return pipeline.Fit(data);
    }

    // Null when there is no saved model or the file cannot be read; the model is then trained again.
    private ITransformer? TryLoad(MLContext context, string modelPath)
    {
        if (!File.Exists(modelPath))
        {
            return null;
        }

        try
        {
            var model = context.Model.Load(modelPath, out _);
            logger.LogInformation("Recommender model loaded from {ModelPath}", modelPath);
            return model;
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Recommender model at {ModelPath} could not be loaded, it is trained again", modelPath);
            return null;
        }
    }

    // Written under a temporary name first, so a stopped process never leaves half a model behind. A failure only
    // costs the next start a training: this process keeps the trained model in memory.
    private void TrySave(MLContext context, ITransformer model, DataViewSchema schema, string modelPath)
    {
        var temporary = $"{modelPath}.{Guid.NewGuid():N}.tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(modelPath)!);
            context.Model.Save(model, schema, temporary);
            File.Move(temporary, modelPath, overwrite: true);
            logger.LogInformation("Recommender model saved to {ModelPath}", modelPath);
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Recommender model could not be saved to {ModelPath}, it stays in memory", modelPath);
            if (File.Exists(temporary))
            {
                File.Delete(temporary);
            }
        }
    }

    // The name changes with the training file, the pipeline or the trainer settings, so an old model is not loaded.
    private static string ModelFileName(string dataPath)
    {
        var settings = string.Join(
            '|',
            PipelineVersion,
            string.Join(',', FeatureColumns),
            RecommenderConstants.RandomSeed.ToString(CultureInfo.InvariantCulture),
            RecommenderConstants.TestFraction.ToString(CultureInfo.InvariantCulture),
            RecommenderConstants.TrainingIterations.ToString(CultureInfo.InvariantCulture),
            RecommenderConstants.L2Regularization.ToString(CultureInfo.InvariantCulture),
            TrainerThreads.ToString(CultureInfo.InvariantCulture));
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(Encoding.UTF8.GetBytes(settings));
        hash.AppendData(File.ReadAllBytes(dataPath));
        return $"{RecommenderConstants.ModelFilePrefix}{Convert.ToHexString(hash.GetHashAndReset())[..12].ToLowerInvariant()}.zip";
    }

    private sealed class ModelRow
    {
        [LoadColumn(0)] public float Gender { get; set; }
        [LoadColumn(1)] public float Age { get; set; }
        [LoadColumn(2)] public float Height { get; set; }
        [LoadColumn(3)] public float Weight { get; set; }
        [LoadColumn(4)] public float Calories { get; set; }
        [LoadColumn(5)] public float WeightChange { get; set; }
        [LoadColumn(6)] public float Workouts { get; set; }
        [LoadColumn(7)] public float Label { get; set; }
    }

    private sealed class ModelOutput
    {
        public float Score { get; set; }
        public float[] FeatureContributions { get; set; } = [];
    }
}
