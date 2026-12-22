using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Tsundoku.Data.Entities;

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
               .HasMaxLength(200);

        builder.Property(volume => volume.Isbn)
               .HasMaxLength(13);

        builder.Property(volume => volume.ListPrice)
               .HasPrecision(10, 2);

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