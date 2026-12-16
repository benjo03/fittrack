using FitTrack.Contracts.Messaging;

namespace FitTrack.Worker.Email;

public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken);
}
