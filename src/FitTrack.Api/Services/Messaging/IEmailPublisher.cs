using FitTrack.Contracts.Messaging;

namespace FitTrack.Api.Services.Messaging;

public interface IEmailPublisher
{
    Task PublishAsync(EmailMessage message, CancellationToken cancellationToken);
}
