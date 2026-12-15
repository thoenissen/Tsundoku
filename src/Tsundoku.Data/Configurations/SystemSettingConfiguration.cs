using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Tsundoku.Data.Entities;

namespace Tsundoku.Data.Configurations;

/// <summary>
/// Database configuration of <see cref="SystemSetting"/>
/// </summary>
public sealed class SystemSettingConfiguration : IEntityTypeConfiguration<SystemSetting>
{
    #region IEntityTypeConfiguration

    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<SystemSetting> builder)
    {
        builder.HasKey(setting => setting.Key);

        builder.Property(setting => setting.Key)
               .HasMaxLength(200);
    }

    #endregion // IEntityTypeConfiguration
}