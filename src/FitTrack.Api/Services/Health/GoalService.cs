using System.Globalization;
using FitTrack.Api.Constants;
using FitTrack.Api.Data;
using FitTrack.Api.Dtos.Common;
using FitTrack.Api.Dtos.Health;
using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;
using FitTrack.Api.Exceptions;
using FitTrack.Api.Services.CurrentUser;
using Microsoft.EntityFrameworkCore;

namespace FitTrack.Api.Services.Health;

public sealed class GoalService(
    FitTrackDbContext context,
    ICurrentUserService currentUser,
    ILogger<GoalService> logger) : IGoalService
{
    public async Task<GoalResponse?> GetCurrentAsync(CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId;
        return await context.UserGoals
            .AsNoTracking()
            .Where(goal => goal.UserId == userId && goal.IsCurrent)
            .Select(goal => new GoalResponse(goal.GoalType, goal.IsCurrent, goal.CreatedAt, goal.TargetWeightKg, goal.TargetDate))
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<PagedResult<GoalResponse>> HistoryAsync(PagedRequest paging, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId;
        var query = context.UserGoals.AsNoTracking().Where(goal => goal.UserId == userId);
        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(goal => goal.CreatedAt)
            .ThenByDescending(goal => goal.Id)
            .Skip(paging.Skip)
            .Take(paging.PageSize)
            .Select(goal => new GoalResponse(goal.GoalType, goal.IsCurrent, goal.CreatedAt, goal.TargetWeightKg, goal.TargetDate))
            .ToListAsync(cancellationToken);

        return new PagedResult<GoalResponse>
        {
            Items = items,
            Page = paging.Page,
            PageSize = paging.PageSize,
            TotalCount = totalCount,
        };
    }

    // A change of type, target weight or target date adds a row; the old one stays as history. The unique index
    // allows one current goal, so the old one is closed in its own save before the new row is inserted, both in
    // one transaction. The same goal again changes nothing.
    public async Task<GoalResponse> SetCurrentAsync(SetGoalRequest request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId;
        var goalType = request.GoalType!.Value;
        await ValidateTargetAsync(userId, goalType, request, cancellationToken);

        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var current = await context.UserGoals.SingleOrDefaultAsync(goal => goal.UserId == userId && goal.IsCurrent, cancellationToken);
        if (current is not null
            && current.GoalType == goalType
            && current.TargetWeightKg == request.TargetWeightKg
            && current.TargetDate == request.TargetDate)
        {
            return ToResponse(current);
        }

        var goal = new UserGoal
        {
            UserId = userId,
            GoalType = goalType,
            IsCurrent = true,
            CreatedAt = DateTime.UtcNow,
            TargetWeightKg = request.TargetWeightKg,
            TargetDate = request.TargetDate,
        };

        try
        {
            if (current is not null)
            {
                current.IsCurrent = false;
                await context.SaveChangesAsync(cancellationToken);
            }

            context.UserGoals.Add(goal);
            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.IsUniqueViolation())
        {
            // A second request of the same user set a current goal between the read and the save.
            throw new ConflictException(GoalMessages.ChangedMeanwhile);
        }

        logger.LogInformation("User {UserId} set the goal to {GoalType}", userId, goalType);
        return ToResponse(goal);
    }

    // Every broken rule is reported at once, each under its own field.
    private async Task ValidateTargetAsync(int userId, GoalType goalType, SetGoalRequest request, CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, string[]>();
        var weight = request.TargetWeightKg;
        var date = request.TargetDate;

        if (goalType == GoalType.Maintain)
        {
            if (weight is not null)
            {
                errors[GoalMessages.TargetWeightField] = [GoalMessages.MaintainNoTarget];
            }

            if (date is not null)
            {
                errors[GoalMessages.TargetDateField] = [GoalMessages.MaintainNoTarget];
            }
        }
        else
        {
            if (weight is null && date is not null)
            {
                errors[GoalMessages.TargetWeightField] = [GoalMessages.TargetWeightRequired];
            }
            else if (weight is not null && decimal.Round(weight.Value, HealthLogLimits.WeightDecimals) != weight.Value)
            {
                errors[GoalMessages.TargetWeightField] = [GoalMessages.TargetWeightDecimals];
            }

            if (date is null && weight is not null)
            {
                errors[GoalMessages.TargetDateField] = [GoalMessages.TargetDateRequired];
            }
            else if (date is not null)
            {
                var now = DateTime.UtcNow;
                if (date < GoalLimits.EarliestTargetDate(now))
                {
                    errors[GoalMessages.TargetDateField] = [GoalMessages.TargetDateTooSoon];
                }
                else if (date > GoalLimits.LatestTargetDate(now))
                {
                    errors[GoalMessages.TargetDateField] = [GoalMessages.TargetDateTooFar];
                }
            }

            if (weight is not null && !errors.ContainsKey(GoalMessages.TargetWeightField))
            {
                await CheckAgainstLatestWeightAsync(userId, goalType, weight.Value, errors, cancellationToken);
            }
        }

        if (errors.Count > 0)
        {
            throw new BusinessException(errors.First().Value[0], errors);
        }
    }

    // Only when the user has logged a weight; without one there is nothing to compare with.
    private async Task CheckAgainstLatestWeightAsync(
        int userId,
        GoalType goalType,
        decimal target,
        Dictionary<string, string[]> errors,
        CancellationToken cancellationToken)
    {
        var latest = await context.HealthLogs
            .AsNoTracking()
            .Where(log => log.UserId == userId)
            .OrderByDescending(log => log.Date)
            .Select(log => (decimal?)log.WeightKg)
            .FirstOrDefaultAsync(cancellationToken);
        if (latest is null)
        {
            return;
        }

        var shown = latest.Value.ToString("0.##", CultureInfo.InvariantCulture).Replace('.', ',');
        if (goalType == GoalType.Lose && target >= latest.Value)
        {
            errors[GoalMessages.TargetWeightField] = [string.Format(CultureInfo.InvariantCulture, GoalMessages.TargetBelowLatest, shown)];
        }
        else if (goalType == GoalType.Gain && target <= latest.Value)
        {
            errors[GoalMessages.TargetWeightField] = [string.Format(CultureInfo.InvariantCulture, GoalMessages.TargetAboveLatest, shown)];
        }
    }

    private static GoalResponse ToResponse(UserGoal goal) =>
        new(goal.GoalType, goal.IsCurrent, goal.CreatedAt, goal.TargetWeightKg, goal.TargetDate);
}
