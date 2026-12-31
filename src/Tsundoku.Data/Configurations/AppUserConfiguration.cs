using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Tsundoku.Data.Entities;

namespace Tsundoku.Data.Configurations;

/// <summary>
/// Database configuration of <see cref="AppUser"/>
/// </summary>
public sealed class AppUserConfiguration : IEntityTypeConfiguration<AppUser>
{
    #region IEntityTypeConfiguration

    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<AppUser> builder)
    {
        builder.Property(user => user.KeycloakSubject)
               .HasMaxLength(255);

        builder.Property(user => user.DisplayName)
               .HasMaxLength(200);

        builder.Property(user => user.Culture)
               .HasMaxLength(35);

        builder.Property(user => user.AniListUserName)
               .HasMaxLength(100);

        builder.HasOne<CoverImage>()
               .WithMany()
               .HasForeignKey(user => user.AniListAvatarImageId);

        builder.HasIndex(user => user.KeycloakSubject)
               .IsUnique();
    }

    #endregion // IEntityTypeConfiguration
}