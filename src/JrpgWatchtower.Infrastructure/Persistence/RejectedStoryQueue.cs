using JrpgWatchtower.Core.Enums;
using Microsoft.EntityFrameworkCore;

namespace JrpgWatchtower.Infrastructure.Persistence;

public static class RejectedStoryQueue
{
    public static async Task RequeueRejectedStoryAsync(
        this JrpgWatchtowerDbContext dbContext,
        Guid newsItemId,
        CancellationToken cancellationToken)
    {
        await using var transaction = dbContext.Database.CurrentTransaction is null
            ? await dbContext.Database.BeginTransactionAsync(cancellationToken)
            : null;
        var updated = await dbContext.NewsItems
            .Where(item => item.Id == newsItemId &&
                           (item.ProcessingStatus == ProcessingStatus.Ignored ||
                            item.ProcessingStatus == ProcessingStatus.Failed) &&
                           !dbContext.Articles.Any(article => article.NewsItemId == item.Id))
            .ExecuteUpdateAsync(
                update => update
                    .SetProperty(item => item.ProcessingStatus, ProcessingStatus.Discovered)
                    .SetProperty(item => item.VerificationStatus, VerificationStatus.Pending),
                cancellationToken);
        if (updated > 0)
        {
            // A saved report would be reused and repeat the old decision.
            await dbContext.ResearchReports
                .Where(report => report.NewsItemId == newsItemId)
                .ExecuteDeleteAsync(cancellationToken);
        }

        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }
    }
}
