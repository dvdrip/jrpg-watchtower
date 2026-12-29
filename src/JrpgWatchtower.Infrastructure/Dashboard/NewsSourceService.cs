using System.Linq.Expressions;
using JrpgWatchtower.Application.DTOs;
using JrpgWatchtower.Application.Interfaces;
using JrpgWatchtower.Core.Entities;
using JrpgWatchtower.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace JrpgWatchtower.Infrastructure.Dashboard;

public sealed class NewsSourceService(JrpgWatchtowerDbContext dbContext) : INewsSourceService
{
    private static readonly Expression<Func<NewsSource, NewsSourceDto>> Projection = source => new NewsSourceDto(
        source.Id,
        source.Name,
        source.WebsiteUrl,
        source.FeedUrl,
        source.SourceType,
        source.IsActive,
        source.ReliabilityLevel,
        source.LastCheckedAt,
        source.CreatedAt);

    private static readonly Func<NewsSource, NewsSourceDto> ToDto = Projection.Compile();

    public async Task<IReadOnlyList<NewsSourceDto>> ListAsync(CancellationToken cancellationToken = default) =>
        await dbContext.NewsSources
            .AsNoTracking()
            .OrderBy(source => source.Name)
            .ThenBy(source => source.Id)
            .Select(Projection)
            .ToListAsync(cancellationToken);

    public async Task<NewsSourceDto> CreateAsync(
        CreateNewsSourceRequest request,
        CancellationToken cancellationToken = default)
    {
        var source = new NewsSource();
        Apply(source, request);
        dbContext.NewsSources.Add(source);
        await dbContext.SaveChangesAsync(cancellationToken);
        return ToDto(source);
    }

    public async Task<NewsSourceDto?> UpdateAsync(
        Guid id,
        UpdateNewsSourceRequest request,
        CancellationToken cancellationToken = default)
    {
        var source = await dbContext.NewsSources.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (source is null)
        {
            return null;
        }

        Apply(source, request);
        source.IsActive = request.IsActive!.Value;
        await dbContext.SaveChangesAsync(cancellationToken);
        return ToDto(source);
    }

    private static void Apply(NewsSource source, NewsSourceRequest request)
    {
        source.Name = request.Name!.Trim();
        source.WebsiteUrl = request.WebsiteUrl!.Trim();
        source.FeedUrl = string.IsNullOrWhiteSpace(request.FeedUrl) ? null : request.FeedUrl.Trim();
        source.SourceType = request.SourceType!.Value;
        source.ReliabilityLevel = request.ReliabilityLevel!.Value;
    }
}
