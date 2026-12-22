using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Tsundoku.Data.Entities;
using Tsundoku.Shared.Features.Series;

namespace Tsundoku.Data.Configurations;

/// <summary>
/// Database configuration of <see cref="Series"/>
/// </summary>
public sealed class SeriesConfiguration : IEntityTypeConfiguration<Series>
{
    #region IEntityTypeConfiguration

    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<Series> builder)
    {
        builder.Property(series => series.Type)
               .HasConversion<string>()
               .HasMaxLength(20);

        builder.Property(series => series.TitleRomaji)
               .HasMaxLength(SeriesLimits.TitleLength);

        builder.Property(series => series.TitleEnglish)
               .HasMaxLength(SeriesLimits.TitleLength);

        builder.Property(series => series.TitleNative)
               .HasMaxLength(SeriesLimits.TitleLength);

        builder.Property(series => series.PublicationStatus)
               .HasConversion<string>()
               .HasMaxLength(20);

        builder.HasOne<CoverImage>()
               .WithMany()
               .HasForeignKey(series => series.CoverImageId);

        builder.HasIndex(series => series.AniListMediaId)
               .IsUnique()
               .HasFilter("NOT is_deleted");
    }

    #endregion // IEntityTypeConfiguration
}