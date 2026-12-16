using System.Text;
using System.Text.Json;
using FitTrack.Contracts.Messaging;
using FitTrack.Worker.Email;
using FitTrack.Worker.Options;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace FitTrack.Api.Tests;

public class EmailDeliveryTests
{
    private sealed class FlakySender(int failures) : IEmailSender
    {
        public int Attempts { get; private set; }

        public Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
        {
            Attempts++;
            return Attempts <= failures
                ? Task.FromException(new InvalidOperationException("SMTP is not available."))
                : Task.CompletedTask;
        }
    }

    private sealed class RecordingDelay : IRetryDelay
    {
        public List<double> Seconds { get; } = [];

        public Task WaitAsync(TimeSpan delay, CancellationToken cancellationToken)
        {
            Seconds.Add(delay.TotalSeconds);
            return Task.CompletedTask;
        }
    }

    private static readonly byte[] ValidBody =
        JsonSerializer.SerializeToUtf8Bytes(new EmailMessage("to@example.com", "Subject", "Body"));

    private static EmailDeliveryHandler Handler(IEmailSender sender, IRetryDelay delay) => new(
        sender,
        delay,
        Microsoft.Extensions.Options.Options.Create(
            new WorkerRetryOptions { MaxRetryAttempts = 4, InitialRetryDelaySeconds = 1 }),
        NullLogger<EmailDeliveryHandler>.Instance);

    [Theory]
    [InlineData(0, new double[0])]
    [InlineData(2, new double[] { 1, 2 })]
    [InlineData(4, new double[] { 1, 2, 4, 8 })]
    public async Task Sends_after_retries_with_growing_delays(int failures, double[] expectedDelays)
    {
        var sender = new FlakySender(failures);
        var delay = new RecordingDelay();

        var delivered = await Handler(sender, delay).DeliverAsync(ValidBody, "id", CancellationToken.None);

        Assert.True(delivered);
        Assert.Equal(failures + 1, sender.Attempts);
        Assert.Equal(expectedDelays, delay.Seconds);
    }

    [Fact]
    public async Task Gives_up_after_the_last_retry()
    {
        var sender = new FlakySender(int.MaxValue);
        var delay = new RecordingDelay();

        var delivered = await Handler(sender, delay).DeliverAsync(ValidBody, "id", CancellationToken.None);

        Assert.False(delivered);
        Assert.Equal(5, sender.Attempts);
        Assert.Equal([1, 2, 4, 8], delay.Seconds);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("null")]
    [InlineData("{}")]
    public async Task Unreadable_message_is_rejected_without_sending(string body)
    {
        var sender = new FlakySender(0);

        var delivered = await Handler(sender, new RecordingDelay())
            .DeliverAsync(Encoding.UTF8.GetBytes(body), "id", CancellationToken.None);

        Assert.False(delivered);
        Assert.Equal(0, sender.Attempts);
    }
}
