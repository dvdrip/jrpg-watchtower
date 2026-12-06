using JrpgWatchtower.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace JrpgWatchtower.Infrastructure.Persistence.Configurations;

public class GameConfiguration : IEntityTypeConfiguration<Game>
{
    public void Configure(EntityTypeBuilder<Game> builder)
    {
        builder.ToTable("Games");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Title).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(4000);
        builder.HasIndex(x => x.Title);
        builder.HasOne(x => x.Franchise).WithMany(x => x.Games).HasForeignKey(x => x.FranchiseId);
    }
}

public class FranchiseConfiguration : IEntityTypeConfiguration<Franchise>
{
    public void Configure(EntityTypeBuilder<Franchise> builder)
    {
        builder.ToTable("Franchises");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(4000);
        builder.HasIndex(x => x.Name).IsUnique();
    }
}

public class WatchlistEntryConfiguration : IEntityTypeConfiguration<WatchlistEntry>
{
    public void Configure(EntityTypeBuilder<WatchlistEntry> builder)
    {
        builder.ToTable("WatchlistEntries", table => table.HasCheckConstraint(
            "CK_WatchlistEntry_SingleTarget",
            "(GameId IS NOT NULL AND FranchiseId IS NULL) OR (GameId IS NULL AND FranchiseId IS NOT NULL)"));
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => x.IsActive);
        builder.HasOne(x => x.Game).WithMany(x => x.WatchlistEntries).HasForeignKey(x => x.GameId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.Franchise).WithMany(x => x.WatchlistEntries).HasForeignKey(x => x.FranchiseId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class WatchlistAliasConfiguration : IEntityTypeConfiguration<WatchlistAlias>
{
    public void Configure(EntityTypeBuilder<WatchlistAlias> builder)
    {
        builder.ToTable("WatchlistAliases");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Alias).HasMaxLength(200).IsRequired();
        builder.HasIndex(x => new { x.WatchlistEntryId, x.Alias }).IsUnique();
        builder.HasOne(x => x.WatchlistEntry).WithMany(x => x.Aliases).HasForeignKey(x => x.WatchlistEntryId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class ExcludedTopicConfiguration : IEntityTypeConfiguration<ExcludedTopic>
{
    public void Configure(EntityTypeBuilder<ExcludedTopic> builder)
    {
        builder.ToTable("ExcludedTopics");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Topic).HasMaxLength(200).IsRequired();
        builder.HasIndex(x => new { x.WatchlistEntryId, x.Topic }).IsUnique();
        builder.HasOne(x => x.WatchlistEntry).WithMany(x => x.ExcludedTopics).HasForeignKey(x => x.WatchlistEntryId).OnDelete(DeleteBehavior.Cascade);
    }
}
