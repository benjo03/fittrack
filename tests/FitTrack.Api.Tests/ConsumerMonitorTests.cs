using FitTrack.Worker;
using FitTrack.Worker.Email;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace FitTrack.Api.Tests;

public class ConsumerMonitorTests
{
    private sealed class FakeLifetime : IHostApplicationLifetime
    {
        public bool Stopped { get; private set; }

        public CancellationToken ApplicationStarted => CancellationToken.None;

        public CancellationToken ApplicationStopping => CancellationToken.None;

        public CancellationToken ApplicationStopped => CancellationToken.None;

        public void StopApplication() => Stopped = true;
    }

    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(5);

    private static async Task AssertExitsAsync(Func<ConsumerMonitor, Task> lose)
    {
        var lifetime = new FakeLifetime();
        var monitor = new ConsumerMonitor(lifetime, NullLogger<ConsumerMonitor>.Instance);
        var previousExitCode = Environment.ExitCode;
        try
        {
            var waiting = monitor.ExitWhenLostAsync("email", CancellationToken.None);
            Assert.False(lifetime.Stopped);

            await lose(monitor);
            await waiting.WaitAsync(Limit);

            Assert.True(lifetime.Stopped);
            Assert.Equal(WorkerConstants.ConsumerLostExitCode, Environment.ExitCode);
        }
        finally
        {
            Environment.ExitCode = previousExitCode;
        }
    }

    [Theory]
    [InlineData(ShutdownInitiator.Peer)]
    [InlineData(ShutdownInitiator.Library)]
    public Task Closed_channel_stops_the_worker(ShutdownInitiator initiator) =>
        AssertExitsAsync(monitor => monitor.OnChannelShutdownAsync(this, new ShutdownEventArgs(initiator, 406, "closed")));

    [Fact]
    public Task Cancelled_consumer_stops_the_worker() =>
        AssertExitsAsync(monitor => monitor.OnConsumerCancelledAsync(this, new ConsumerEventArgs(["tag"])));

    [Fact]
    public async Task Closing_the_channel_on_shutdown_is_not_a_failure()
    {
        var lifetime = new FakeLifetime();
        var monitor = new ConsumerMonitor(lifetime, NullLogger<ConsumerMonitor>.Instance);
        using var stopping = new CancellationTokenSource();
        var waiting = monitor.ExitWhenLostAsync("email", stopping.Token);

        await monitor.OnChannelShutdownAsync(this, new ShutdownEventArgs(ShutdownInitiator.Application, 200, "bye"));
        await stopping.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiting.WaitAsync(Limit));
        Assert.False(lifetime.Stopped);
    }
}
