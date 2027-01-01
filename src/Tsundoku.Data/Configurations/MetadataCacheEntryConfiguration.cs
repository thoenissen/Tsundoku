using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Tsundoku.Data.Entities;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Data.Configurations;

/// <summary>
/// Database configuration of <see cref="MetadataCacheEntry"/>
/// </summary>
public sealed class MetadataCacheEntryConfiguration : IEntityTypeConfiguration<MetadataCacheEntry>
{
    #region IEntityTypeConfiguration

    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<MetadataCacheEntry> builder)
    {
        builder.HasKey(entry => entry.Isbn);

        builder.Property(entry => entry.Isbn)
               .HasMaxLength(VolumeLimits.IsbnLength)
               .ValueGeneratedNever();

        // Expired entries are deleted by this value.
        builder.HasIndex(entry => entry.ExpiresAt);
    }

    #endregion // IEntityTypeConfiguration
}