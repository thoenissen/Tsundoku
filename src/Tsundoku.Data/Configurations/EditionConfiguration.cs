using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Tsundoku.Data.Entities;

namespace Tsundoku.Data.Configurations;

/// <summary>
/// Database configuration of <see cref="Edition"/>
/// </summary>
public sealed class EditionConfiguration : IEntityTypeConfiguration<Edition>
{
    #region IEntityTypeConfiguration

    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<Edition> builder)
    {
        builder.Property(edition => edition.Name)
               .HasMaxLength(200);

        builder.Property(edition => edition.Language)
               .HasConversion<string>()
               .HasMaxLength(20);

        builder.Property(edition => edition.Publisher)
               .HasMaxLength(200);

        builder.HasOne<Series>()
               .WithMany()
               .HasForeignKey(edition => edition.SeriesId);
    }

    #endregion // IEntityTypeConfiguration
}