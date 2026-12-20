using System.Globalization;
using FitTrack.Api.Constants;
using FitTrack.Api.Services.Payments;
using FitTrack.Contracts.Messaging;
using Microsoft.EntityFrameworkCore;

namespace FitTrack.Api.Services.ClientPlans;

public sealed partial class ClientPlanService
{
    // E-mails go out after the change is saved. A failed publish is only logged: the change must stay.
    private async Task SendAcceptedEmailAsync(int id, CancellationToken cancellationToken)
    {
        var info = await ReadMailInfoAsync(id, cancellationToken);
        await PublishAsync(
            new EmailMessage(
                info.ClientEmail,
                EmailTexts.PlanAcceptedSubject,
                EmailTexts.PlanAcceptedBody(
                    info.ClientFirstName,
                    info.PlanName,
                    info.StartDate!.Value.ToString(ClientPlanMessages.DateFormat, CultureInfo.InvariantCulture),
                    info.EndDate!.Value.ToString(ClientPlanMessages.DateFormat, CultureInfo.InvariantCulture))),
            cancellationToken);
    }

    private async Task SendCancelledEmailsAsync(
        int id,
        ClientPlanActor actor,
        string reason,
        bool rejected,
        string? refundText,
        CancellationToken cancellationToken)
    {
        var info = await ReadMailInfoAsync(id, cancellationToken);
        var byWhom = ClientPlanMessages.ActorLabel(actor.Role);

        await PublishAsync(
            new EmailMessage(
                info.ClientEmail,
                rejected ? EmailTexts.PlanRejectedSubject : EmailTexts.PlanCancelledSubject,
                EmailTexts.PlanCancelledClientBody(info.ClientFirstName, info.PlanName, byWhom, reason, rejected, refundText)),
            cancellationToken);

        // The trainer hears about a paid plan that somebody else cancelled; he made his own decision himself.
        if (refundText is not null && actor.Role != AppRoles.Trainer)
        {
            await PublishAsync(
                new EmailMessage(
                    info.TrainerEmail,
                    EmailTexts.PlanCancelledSubject,
                    EmailTexts.PlanCancelledTrainerBody(info.TrainerFirstName, info.PlanName, info.ClientName, byWhom, reason)),
                cancellationToken);
        }
    }

    private async Task<MailInfo> ReadMailInfoAsync(int id, CancellationToken cancellationToken) =>
        await context.ClientPlans
            .AsNoTracking()
            .Where(item => item.Id == id)
            .Select(item => new MailInfo(
                item.Client.Email,
                item.Client.FirstName,
                item.Client.FirstName + " " + item.Client.LastName,
                item.Plan.Trainer!.Email,
                item.Plan.Trainer!.FirstName,
                item.Plan.Name,
                item.StartDate,
                item.EndDate))
            .SingleAsync(cancellationToken);

    private async Task PublishAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(AuthConstants.EmailPublishTimeoutSeconds));
        try
        {
            await emailPublisher.PublishAsync(message, timeout.Token);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError(exception, "A purchase e-mail could not be published");
        }
    }

    private sealed record MailInfo(
        string ClientEmail,
        string ClientFirstName,
        string ClientName,
        string TrainerEmail,
        string TrainerFirstName,
        string PlanName,
        DateOnly? StartDate,
        DateOnly? EndDate);
}
