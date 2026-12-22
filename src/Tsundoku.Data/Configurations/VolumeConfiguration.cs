using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Tsundoku.Data.Entities;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Data.Configurations;

/// <summary>
/// Database configuration of <see cref="Volume"/>
/// </summary>
public sealed class VolumeConfiguration : IEntityTypeConfiguration<Volume>
{
    #region IEntityTypeConfiguration

    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<Volume> builder)
    {
        builder.Property(volume => volume.Label)
               .HasMaxLength(VolumeLimits.LabelLength);

        builder.Property(volume => volume.Isbn)
               .HasMaxLength(VolumeLimits.IsbnLength);

        builder.Property(volume => volume.ListPrice)
               .HasPrecision(VolumeLimits.ListPricePrecision, VolumeLimits.ListPriceScale);

        builder.Property(volume => volume.Status)
               .HasConversion<string>()
               .HasMaxLength(20);

        builder.HasOne<Edition>()
               .WithMany()
               .HasForeignKey(volume => volume.EditionId);

        builder.HasOne<CoverImage>()
               .WithMany()
               .HasForeignKey(volume => volume.CoverImageId);

        builder.HasIndex(volume => volume.Isbn)
               .IsUnique()
               .HasFilter("isbn IS NOT NULL AND NOT is_deleted");
    }

    #endregion // IEntityTypeConfiguration
}