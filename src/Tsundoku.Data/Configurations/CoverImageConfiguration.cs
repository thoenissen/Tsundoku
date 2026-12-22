using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Tsundoku.Data.Entities;

namespace Tsundoku.Data.Configurations;

/// <summary>
/// Database configuration of <see cref="CoverImage"/>
/// </summary>
public sealed class CoverImageConfiguration : IEntityTypeConfiguration<CoverImage>
{
    #region IEntityTypeConfiguration

    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<CoverImage> builder)
    {
        builder.Property(image => image.ContentType)
               .HasMaxLength(100);

        builder.Property(image => image.Source)
               .HasMaxLength(2048);
    }

    #endregion // IEntityTypeConfiguration
}