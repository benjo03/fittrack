using System.Text.Json;
using FitTrack.Contracts.Messaging;
using FitTrack.Worker.Options;
using Microsoft.Extensions.Options;

namespace FitTrack.Worker.Email;

public sealed class EmailDeliveryHandler(
    IEmailSender sender,
    IRetryDelay retryDelay,
    IOptions<WorkerRetryOptions> options,
    ILogger<EmailDeliveryHandler> logger)
{
    // Returns false when the message has to go to the dead-letter queue.
    public async Task<bool> DeliverAsync(
        ReadOnlyMemory<byte> body,
        string? messageId,
        CancellationToken cancellationToken)
    {
        var message = Read(body, messageId);
        if (message is null)
        {
            return false;
        }

        var retries = options.Value.MaxRetryAttempts;
        var delay = TimeSpan.FromSeconds(options.Value.InitialRetryDelaySeconds);

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await sender.SendAsync(message, cancellationToken);
                logger.LogInformation("E-mail {MessageId} sent on attempt {Attempt}", messageId, attempt);
                return true;
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                if (attempt > retries)
                {
                    logger.LogError(
                        exception,
                        "E-mail {MessageId} failed after {Attempt} attempts, sending it to the dead-letter queue",
                        messageId,
                        attempt);
                    return false;
                }

                logger.LogWarning(
                    exception,
                    "E-mail {MessageId} failed on attempt {Attempt}, retrying in {DelaySeconds} s",
                    messageId,
                    attempt,
                    delay.TotalSeconds);
            }

            await retryDelay.WaitAsync(delay, cancellationToken);
            delay *= WorkerConstants.BackoffMultiplier;
        }
    }

    private EmailMessage? Read(ReadOnlyMemory<byte> body, string? messageId)
    {
        try
        {
            var message = JsonSerializer.Deserialize<EmailMessage>(body.Span);
            if (message is { To.Length: > 0, Subject: not null, Body: not null })
            {
                return message;
            }

            logger.LogError("Message {MessageId} is not a complete e-mail, sending it to the dead-letter queue", messageId);
        }
        catch (JsonException exception)
        {
            logger.LogError(exception, "Message {MessageId} cannot be read, sending it to the dead-letter queue", messageId);
        }

        return null;
    }
}
