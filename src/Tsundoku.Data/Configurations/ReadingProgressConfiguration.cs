using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Tsundoku.Data.Entities;

namespace Tsundoku.Data.Configurations;

/// <summary>
/// Database configuration of <see cref="ReadingProgress"/>
/// </summary>
public sealed class ReadingProgressConfiguration : IEntityTypeConfiguration<ReadingProgress>
{
    #region IEntityTypeConfiguration

    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<ReadingProgress> builder)
    {
        builder.Property(progress => progress.ListStatus)
               .HasConversion<string>()
               .HasMaxLength(20);

        builder.HasOne<AppUser>()
               .WithMany()
               .HasForeignKey(progress => progress.UserId);

        builder.HasIndex(progress => new
                                     {
                                         progress.UserId,
                                         progress.AniListMediaId
                                     })
               .IsUnique()
               .HasFilter("NOT is_deleted");
    }

    #endregion // IEntityTypeConfiguration
}