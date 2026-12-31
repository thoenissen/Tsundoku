using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Tsundoku.Data.Entities;

namespace Tsundoku.Data.Configurations;

/// <summary>
/// Database configuration of <see cref="VolumeReadOverride"/>
/// </summary>
public sealed class VolumeReadOverrideConfiguration : IEntityTypeConfiguration<VolumeReadOverride>
{
    #region IEntityTypeConfiguration

    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<VolumeReadOverride> builder)
    {
        builder.HasOne<AppUser>()
               .WithMany()
               .HasForeignKey(readOverride => readOverride.UserId);

        builder.HasOne<Volume>()
               .WithMany()
               .HasForeignKey(readOverride => readOverride.VolumeId);

        builder.HasIndex(readOverride => new
                                         {
                                             readOverride.UserId,
                                             readOverride.VolumeId
                                         })
               .IsUnique()
               .HasFilter("NOT is_deleted");
    }

    #endregion // IEntityTypeConfiguration
}