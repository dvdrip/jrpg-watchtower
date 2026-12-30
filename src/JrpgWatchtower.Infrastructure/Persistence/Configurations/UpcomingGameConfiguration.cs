using JrpgWatchtower.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace JrpgWatchtower.Infrastructure.Persistence.Configurations;

public class UpcomingGameConfiguration : IEntityTypeConfiguration<UpcomingGame>
{
    public const int TitleLength = 200;
    public const int TextLength = 1000;
    public const int UrlLength = 500;

    public void Configure(EntityTypeBuilder<UpcomingGame> builder)
    {
        builder.ToTable("UpcomingGames");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => x.SteamAppId).IsUnique();
        builder.Property(x => x.Title).HasMaxLength(TitleLength).IsRequired();
        builder.Property(x => x.Summary).HasMaxLength(TextLength).IsRequired();
        builder.Property(x => x.ImageUrl).HasMaxLength(UrlLength);
        builder.Property(x => x.PartyQuote).HasMaxLength(TextLength);
        builder.Property(x => x.PartySize).HasMaxLength(50);
        builder.Property(x => x.RecruitCount).HasMaxLength(50);
        builder.Property(x => x.TownBuildingQuote).HasMaxLength(TextLength);
        builder.Property(x => x.Players).HasMaxLength(100).IsRequired();
    }
}
