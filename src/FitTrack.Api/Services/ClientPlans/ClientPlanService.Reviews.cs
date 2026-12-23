using FitTrack.Api.Constants;
using FitTrack.Api.Data;
using FitTrack.Api.Dtos.ClientPlans;
using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;
using FitTrack.Api.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace FitTrack.Api.Services.ClientPlans;

public sealed partial class ClientPlanService
{
    // One rating for one completed purchase, by the client who bought it. Completed is a final status, so it cannot
    // change between the check and the save; two ratings sent together are stopped by the unique index.
    public async Task<ClientPlanDetailsResponse> ReviewAsync(int id, CreateReviewRequest request, CancellationToken cancellationToken)
    {
        var clientId = currentUser.UserId;
        var status = await context.ClientPlans
            .Where(item => item.Id == id && item.ClientId == clientId)
            .Select(item => (ClientPlanStatus?)item.Status)
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException(ClientPlanMessages.NotFound);

        if (status != ClientPlanStatus.Completed)
        {
            throw new BusinessException(ClientPlanMessages.ReviewOnlyCompleted);
        }

        if (await context.Reviews.AnyAsync(review => review.ClientPlanId == id, cancellationToken))
        {
            throw new ConflictException(ClientPlanMessages.AlreadyReviewed);
        }

        var comment = request.Comment?.Trim();
        context.Reviews.Add(new Review
        {
            ClientPlanId = id,
            Rating = request.Rating!.Value,
            Comment = string.IsNullOrEmpty(comment) ? null : comment,
            CreatedAt = DateTime.UtcNow,
        });

        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.IsUniqueViolation())
        {
            throw new ConflictException(ClientPlanMessages.AlreadyReviewed);
        }

        logger.LogInformation("Purchase {ClientPlanId} rated by client {ClientId}", id, clientId);
        return await GetAsync(id, cancellationToken);
    }
}
