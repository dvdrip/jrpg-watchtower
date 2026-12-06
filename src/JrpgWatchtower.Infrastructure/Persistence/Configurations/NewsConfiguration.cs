using JrpgWatchtower.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace JrpgWatchtower.Infrastructure.Persistence.Configurations;

public class NewsSourceConfiguration : IEntityTypeConfiguration<NewsSource>
{
    public void Configure(EntityTypeBuilder<NewsSource> builder)
    {
        builder.ToTable("NewsSources");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.Property(x => x.WebsiteUrl).HasMaxLength(2048).IsRequired();
        builder.Property(x => x.FeedUrl).HasMaxLength(2048);
        builder.HasIndex(x => x.IsActive);
    }
}

public class NewsItemConfiguration : IEntityTypeConfiguration<NewsItem>
{
    public void Configure(EntityTypeBuilder<NewsItem> builder)
    {
        builder.ToTable("NewsItems");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Title).HasMaxLength(500).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(4000);
        builder.Property(x => x.OriginalUrl).HasMaxLength(2048).IsRequired();
        builder.Property(x => x.NormalizedUrl).HasMaxLength(2048).IsRequired();
        builder.Property(x => x.ContentHash).HasMaxLength(64).IsRequired();
        builder.HasIndex(x => x.NormalizedUrl).IsUnique();
        builder.HasIndex(x => x.ContentHash);
        builder.HasIndex(x => x.ProcessingStatus);
        builder.HasIndex(x => x.VerificationStatus);
        builder.HasOne(x => x.DuplicateOf).WithMany().HasForeignKey(x => x.DuplicateOfNewsItemId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class NewsItemSourceConfiguration : IEntityTypeConfiguration<NewsItemSource>
{
    public void Configure(EntityTypeBuilder<NewsItemSource> builder)
    {
        builder.ToTable("NewsItemSources");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.SourceUrl).HasMaxLength(2048).IsRequired();
        builder.Property(x => x.SourceTitle).HasMaxLength(500);
        builder.HasIndex(x => new { x.NewsItemId, x.NewsSourceId, x.SourceUrl }).IsUnique();
        builder.HasOne(x => x.NewsItem).WithMany(x => x.Sources).HasForeignKey(x => x.NewsItemId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.NewsSource).WithMany().HasForeignKey(x => x.NewsSourceId).OnDelete(DeleteBehavior.Restrict);
    }
}
