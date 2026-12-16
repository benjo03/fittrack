using System.Collections.Concurrent;
using FitTrack.Api.Services.Messaging;
using FitTrack.Contracts.Messaging;

namespace FitTrack.Api.Tests;

internal sealed class FakeEmailPublisher : IEmailPublisher
{
    private readonly ConcurrentQueue<EmailMessage> _messages = new();

    public bool Fails { get; set; }

    public IReadOnlyList<EmailMessage> Messages => _messages.ToArray();

    public Task PublishAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        if (Fails)
        {
            throw new InvalidOperationException("The broker is not available.");
        }

        _messages.Enqueue(message);
        return Task.CompletedTask;
    }
}
