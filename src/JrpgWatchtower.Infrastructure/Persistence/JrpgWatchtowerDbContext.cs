using JrpgWatchtower.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace JrpgWatchtower.Infrastructure.Persistence;

public class JrpgWatchtowerDbContext(DbContextOptions<JrpgWatchtowerDbContext> options) : DbContext(options)
{
    public DbSet<Game> Games => Set<Game>();
    public DbSet<Franchise> Franchises => Set<Franchise>();
    public DbSet<WatchlistEntry> WatchlistEntries => Set<WatchlistEntry>();
    public DbSet<WatchlistAlias> WatchlistAliases => Set<WatchlistAlias>();
    public DbSet<ExcludedTopic> ExcludedTopics => Set<ExcludedTopic>();
    public DbSet<NewsSource> NewsSources => Set<NewsSource>();
    public DbSet<NewsItem> NewsItems => Set<NewsItem>();
    public DbSet<NewsItemSource> NewsItemSources => Set<NewsItemSource>();
    public DbSet<ResearchReport> ResearchReports => Set<ResearchReport>();
    public DbSet<Article> Articles => Set<Article>();
    public DbSet<Publication> Publications => Set<Publication>();
    public DbSet<UpcomingGame> UpcomingGames => Set<UpcomingGame>();
    public DbSet<ProcessingJob> ProcessingJobs => Set<ProcessingJob>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(JrpgWatchtowerDbContext).Assembly);
        base.OnModelCreating(modelBuilder);
    }
}
