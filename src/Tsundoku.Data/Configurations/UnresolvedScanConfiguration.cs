using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Tsundoku.Data.Entities;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Data.Configurations;

/// <summary>
/// Database configuration of <see cref="UnresolvedScan"/>
/// </summary>
/// <remarks>
/// The ISBN is not unique: two devices can record the same book while they are offline, and nobody could act on a rejected command.
/// </remarks>
public sealed class UnresolvedScanConfiguration : IEntityTypeConfiguration<UnresolvedScan>
{
    #region IEntityTypeConfiguration

    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<UnresolvedScan> builder)
    {
        builder.Property(scan => scan.Isbn)
               .HasMaxLength(VolumeLimits.IsbnLength);

        builder.HasOne<AppUser>()
               .WithMany()
               .HasForeignKey(scan => scan.UserId);

        builder.HasOne<Volume>()
               .WithMany()
               .HasForeignKey(scan => scan.ResolvedVolumeId);
    }

    #endregion // IEntityTypeConfiguration
}