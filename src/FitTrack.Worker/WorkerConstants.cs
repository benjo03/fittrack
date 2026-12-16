namespace FitTrack.Worker;

public static class WorkerConstants
{
    // The Docker healthcheck in docker-compose.yml reads the modification time of this file.
    public const string HeartbeatFilePath = "/tmp/worker-heartbeat";

    public const int HeartbeatIntervalSeconds = 10;

    public const string ClientName = "FitTrack.Worker";
    public const int InitialConnectDelaySeconds = 1;
    public const int MaxConnectDelaySeconds = 30;
    public const int BackoffMultiplier = 2;
    public const int ConsumerLostExitCode = 1;
    public const int ImplicitTlsSmtpPort = 465;
    public const int SmtpTimeoutMilliseconds = 30_000;
}
