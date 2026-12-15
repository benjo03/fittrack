namespace FitTrack.Worker;

public static class WorkerConstants
{
    // The Docker healthcheck in docker-compose.yml reads the modification time of this file.
    public const string HeartbeatFilePath = "/tmp/worker-heartbeat";

    public const int HeartbeatIntervalSeconds = 10;
}
