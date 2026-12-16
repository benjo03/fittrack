using RabbitMQ.Client.Events;

namespace FitTrack.Worker.Email;

// A closed channel or a cancelled consumer receives nothing more, while the process and its heartbeat
// keep running. The Worker then exits, so Docker restarts it with a new consumer.
public sealed class ConsumerMonitor(IHostApplicationLifetime lifetime, ILogger<ConsumerMonitor> logger)
{
    private readonly TaskCompletionSource<string> _lost = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public Task OnChannelShutdownAsync(object sender, ShutdownEventArgs args)
    {
        // Closing the channel ourselves during shutdown is not a failure.
        if (args.Initiator != RabbitMQ.Client.ShutdownInitiator.Application)
        {
            _lost.TrySetResult($"channel closed with code {args.ReplyCode}: {args.ReplyText}");
        }

        return Task.CompletedTask;
    }

    public Task OnConsumerCancelledAsync(object sender, ConsumerEventArgs args)
    {
        _lost.TrySetResult("consumer cancelled by the broker");
        return Task.CompletedTask;
    }

    public async Task ExitWhenLostAsync(string queue, CancellationToken cancellationToken)
    {
        var reason = await _lost.Task.WaitAsync(cancellationToken);
        logger.LogError("Stopped consuming queue {Queue}, {Reason}. The Worker is exiting", queue, reason);
        Environment.ExitCode = WorkerConstants.ConsumerLostExitCode;
        lifetime.StopApplication();
    }
}
