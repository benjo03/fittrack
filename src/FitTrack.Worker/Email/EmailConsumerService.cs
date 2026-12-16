using FitTrack.Contracts.Messaging;
using FitTrack.Contracts.Options;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace FitTrack.Worker.Email;

public sealed class EmailConsumerService(
    EmailDeliveryHandler handler,
    IRetryDelay retryDelay,
    ConsumerMonitor monitor,
    IOptions<RabbitMqOptions> options,
    ILogger<EmailConsumerService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var queue = options.Value.EmailQueue;

        await using var connection = await ConnectAsync(stoppingToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);
        await EmailQueueTopology.DeclareAsync(channel, queue, stoppingToken);

        // One message at a time, so a message that is being retried does not let others pile up unacknowledged.
        await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false, stoppingToken);

        channel.CallbackExceptionAsync += (_, args) =>
        {
            logger.LogError(args.Exception, "Handling a message from queue {Queue} failed", queue);
            return Task.CompletedTask;
        };

        channel.ChannelShutdownAsync += monitor.OnChannelShutdownAsync;

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.UnregisteredAsync += monitor.OnConsumerCancelledAsync;
        consumer.ReceivedAsync += async (_, delivery) =>
        {
            var delivered = await handler.DeliverAsync(delivery.Body, delivery.BasicProperties.MessageId, stoppingToken);
            if (delivered)
            {
                await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, stoppingToken);
            }
            else
            {
                await channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: false, stoppingToken);
            }
        };

        await channel.BasicConsumeAsync(queue, autoAck: false, consumer, stoppingToken);
        logger.LogInformation("Consuming queue {Queue}", queue);

        await monitor.ExitWhenLostAsync(queue, stoppingToken);
    }

    // The broker can be unavailable when the Worker starts, also after an exit caused by a lost connection.
    private async Task<IConnection> ConnectAsync(CancellationToken cancellationToken)
    {
        var factory = RabbitMqConnectionFactory.Create(options.Value, WorkerConstants.ClientName);
        var delaySeconds = WorkerConstants.InitialConnectDelaySeconds;

        while (true)
        {
            try
            {
                return await factory.CreateConnectionAsync(cancellationToken);
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogWarning(exception, "RabbitMQ is not reachable, retrying in {DelaySeconds} s", delaySeconds);
            }

            await retryDelay.WaitAsync(TimeSpan.FromSeconds(delaySeconds), cancellationToken);
            delaySeconds = Math.Min(delaySeconds * WorkerConstants.BackoffMultiplier, WorkerConstants.MaxConnectDelaySeconds);
        }
    }
}
