using JrpgWatchtower.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace JrpgWatchtower.Infrastructure.Persistence.Configurations;

public class ResearchReportConfiguration : IEntityTypeConfiguration<ResearchReport>
{
    public void Configure(EntityTypeBuilder<ResearchReport> builder)
    {
        builder.ToTable("ResearchReports");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Summary).HasMaxLength(8000);
        builder.Property(x => x.ClaimsJson).IsRequired();
        builder.Property(x => x.SupportingSourcesJson).IsRequired();
        builder.HasIndex(x => x.NewsItemId).IsUnique();
        builder.HasOne(x => x.NewsItem).WithMany().HasForeignKey(x => x.NewsItemId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class ArticleConfiguration : IEntityTypeConfiguration<Article>
{
    public void Configure(EntityTypeBuilder<Article> builder)
    {
        builder.ToTable("Articles");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Title).HasMaxLength(500).IsRequired();
        builder.Property(x => x.Subtitle).HasMaxLength(500);
        builder.Property(x => x.BodyMarkdown).IsRequired();
        builder.Property(x => x.WritingModel).HasMaxLength(200);
        builder.HasIndex(x => x.NewsItemId).IsUnique();
        builder.HasIndex(x => x.Status);
        builder.HasOne(x => x.NewsItem).WithMany().HasForeignKey(x => x.NewsItemId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class PublicationConfiguration : IEntityTypeConfiguration<Publication>
{
    public void Configure(EntityTypeBuilder<Publication> builder)
    {
        builder.ToTable("Publications");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Platform).HasMaxLength(100).IsRequired();
        builder.Property(x => x.ExternalPostId).HasMaxLength(500);
        builder.Property(x => x.ExternalUrl).HasMaxLength(2048);
        builder.Property(x => x.LastError).HasMaxLength(4000);
        builder.HasIndex(x => x.Status);
        builder.HasOne(x => x.Article).WithMany(x => x.Publications).HasForeignKey(x => x.ArticleId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class ProcessingJobConfiguration : IEntityTypeConfiguration<ProcessingJob>
{
    public void Configure(EntityTypeBuilder<ProcessingJob> builder)
    {
        builder.ToTable("ProcessingJobs");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.ErrorMessage).HasMaxLength(4000);
        builder.HasIndex(x => x.Status);
        builder.HasIndex(x => x.JobType);
        builder.HasOne(x => x.NewsItem).WithMany().HasForeignKey(x => x.NewsItemId).OnDelete(DeleteBehavior.SetNull);
    }
}
