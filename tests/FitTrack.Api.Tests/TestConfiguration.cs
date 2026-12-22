namespace FitTrack.Api.Tests;

internal static class TestConfiguration
{
    // A complete, valid set of the flat .env keys. Values are fake and only used in tests.
    public static Dictionary<string, string?> Valid() => new()
    {
        ["DB_CONNECTION_STRING"] = "Server=db;Database=test;User Id=sa;Password=x",
        ["JWT_KEY"] = new string('k', 64),
        ["JWT_ISSUER"] = "issuer",
        ["JWT_AUDIENCE"] = "audience",
        ["JWT_EXPIRY_MINUTES"] = "120",
        ["RABBITMQ_HOST"] = "rabbitmq",
        ["RABBITMQ_PORT"] = "5672",
        ["RABBITMQ_USERNAME"] = "user",
        ["RABBITMQ_PASSWORD"] = "pass",
        ["RABBITMQ_VIRTUAL_HOST"] = "/",
        ["RABBITMQ_EMAIL_QUEUE"] = "email",
        ["RABBITMQ_SENDER"] = "sender",
        ["WORKER_MAX_RETRY_ATTEMPTS"] = "4",
        ["WORKER_INITIAL_RETRY_DELAY_SECONDS"] = "1",
        ["SMTP_HOST"] = "smtp",
        ["SMTP_PORT"] = "587",
        ["SMTP_USE_SSL"] = "true",
        ["SMTP_USERNAME"] = "user",
        ["SMTP_PASSWORD"] = "pass",
        ["SMTP_FROM_ADDRESS"] = "from@example.com",
        ["SMTP_FROM_NAME"] = "FitTrack",
        ["PAYMENT_CURRENCY"] = "bam",
        ["STRIPE_SECRET_KEY"] = "sk_test_fake",
        ["STRIPE_PUBLISHABLE_KEY"] = "pk_test_fake",
        ["STRIPE_WEBHOOK_SECRET"] = "whsec",
        ["CORS_ALLOWED_ORIGINS"] = "http://localhost:5000",
        ["UPLOADS_PATH"] = "/app/uploads",
        ["UPLOAD_MAX_SIZE_BYTES"] = "5242880",
        ["PASSWORD_RESET_CODE_EXPIRY_MINUTES"] = "15",
        ["WORKOUT_FORGOTTEN_THRESHOLD_MINUTES"] = "180",
        ["RECOMMENDER_PHASE2_MIN_DAYS"] = "14",
        ["RECOMMENDER_WINDOW_DAYS"] = "30",
        ["RECOMMENDER_MODEL_DIR"] = Path.Combine(Path.GetTempPath(), "fittrack-test-models"),
        ["RECOMMENDER_TRAINING_DATA_PATH"] = "SeedData/Recommender/training-data.csv",
    };
}
