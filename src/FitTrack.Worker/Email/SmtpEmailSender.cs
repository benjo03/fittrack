using FitTrack.Contracts.Messaging;
using FitTrack.Worker.Options;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace FitTrack.Worker.Email;

public sealed class SmtpEmailSender(IOptions<SmtpOptions> options) : IEmailSender
{
    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        var settings = options.Value;

        using var mail = new MimeMessage();
        mail.From.Add(new MailboxAddress(settings.FromName, settings.FromAddress));
        mail.To.Add(MailboxAddress.Parse(message.To));
        mail.Subject = message.Subject;
        mail.Body = new TextPart("plain") { Text = message.Body };

        using var client = new SmtpClient();
        client.Timeout = WorkerConstants.SmtpTimeoutMilliseconds;
        await client.ConnectAsync(settings.Host, settings.Port, SocketOptions(settings), cancellationToken);
        await client.AuthenticateAsync(settings.Username, settings.Password, cancellationToken);
        await client.SendAsync(new SendRequest(mail), cancellationToken);
        await client.DisconnectAsync(quit: true, cancellationToken);
    }

    // With SSL on, port 465 encrypts from the first byte and every other port upgrades with STARTTLS.
    private static SecureSocketOptions SocketOptions(SmtpOptions settings)
    {
        if (!settings.UseSsl)
        {
            return SecureSocketOptions.None;
        }

        return settings.Port == WorkerConstants.ImplicitTlsSmtpPort
            ? SecureSocketOptions.SslOnConnect
            : SecureSocketOptions.StartTls;
    }
}
