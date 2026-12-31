using Microsoft.EntityFrameworkCore;
using TavernBoard.Core.Entities;

namespace TavernBoard.Infrastructure.Persistence;

public class TavernBoardDbContext(DbContextOptions<TavernBoardDbContext> options) : DbContext(options)
{
    public DbSet<Game> Games => Set<Game>();
    public DbSet<Franchise> Franchises => Set<Franchise>();
    public DbSet<WatchlistEntry> WatchlistEntries => Set<WatchlistEntry>();
    public DbSet<WatchlistAlias> WatchlistAliases => Set<WatchlistAlias>();
    public DbSet<ExcludedTopic> ExcludedTopics => Set<ExcludedTopic>();
    public DbSet<NewsSource> NewsSources => Set<NewsSource>();
    public DbSet<NewsItem> NewsItems => Set<NewsItem>();
    public DbSet<NewsItemSource> NewsItemSources => Set<NewsItemSource>();
    public DbSet<UpcomingGame> UpcomingGames => Set<UpcomingGame>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(TavernBoardDbContext).Assembly);
        base.OnModelCreating(modelBuilder);
    }
}
