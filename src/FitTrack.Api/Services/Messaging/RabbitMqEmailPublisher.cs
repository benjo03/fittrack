using System.Text.Json;
using FitTrack.Contracts.Messaging;
using FitTrack.Contracts.Options;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace FitTrack.Api.Services.Messaging;

// One connection and one channel for the whole API. A channel is not thread safe, so publishing is serialized.
public sealed class RabbitMqEmailPublisher(
    IOptions<RabbitMqOptions> options,
    ILogger<RabbitMqEmailPublisher> logger) : IEmailPublisher, IAsyncDisposable
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private IConnection? _connection;
    private IChannel? _channel;

    public async Task PublishAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        var properties = new BasicProperties
        {
            AppId = settings.Sender,
            ContentType = "application/json",
            DeliveryMode = DeliveryModes.Persistent,
            MessageId = Guid.NewGuid().ToString(),
        };

        await _gate.WaitAsync(cancellationToken);
        try
        {
            var channel = await GetChannelAsync(cancellationToken);

            // With publisher confirmations on, this completes only when the broker has taken the message.
            await channel.BasicPublishAsync(
                exchange: string.Empty,
                routingKey: settings.EmailQueue,
                mandatory: true,
                basicProperties: properties,
                body: JsonSerializer.SerializeToUtf8Bytes(message),
                cancellationToken: cancellationToken);
        }
        finally
        {
            _gate.Release();
        }

        logger.LogInformation("E-mail message {MessageId} published", properties.MessageId);
    }

    public async ValueTask DisposeAsync()
    {
        if (_channel is not null)
        {
            await _channel.DisposeAsync();
        }

        if (_connection is not null)
        {
            await _connection.DisposeAsync();
        }

        _gate.Dispose();
    }

    private async Task<IChannel> GetChannelAsync(CancellationToken cancellationToken)
    {
        if (_channel is { IsOpen: true })
        {
            return _channel;
        }

        var settings = options.Value;

        // Automatic recovery restores a lost connection, so it is created only once.
        _connection ??= await RabbitMqConnectionFactory
            .Create(settings, settings.Sender)
            .CreateConnectionAsync(cancellationToken);

        if (_channel is not null)
        {
            await _channel.DisposeAsync();
            _channel = null;
        }

        var channel = await _connection.CreateChannelAsync(
            new CreateChannelOptions(
                publisherConfirmationsEnabled: true,
                publisherConfirmationTrackingEnabled: true),
            cancellationToken);
        await EmailQueueTopology.DeclareAsync(channel, settings.EmailQueue, cancellationToken);
        _channel = channel;
        return channel;
    }
}
