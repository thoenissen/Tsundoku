using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Tsundoku.Data.Entities;

namespace Tsundoku.Data.Configurations;

/// <summary>
/// Database configuration of <see cref="CommandLog"/>
/// </summary>
public sealed class CommandLogConfiguration : IEntityTypeConfiguration<CommandLog>
{
    #region IEntityTypeConfiguration

    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<CommandLog> builder)
    {
        builder.HasKey(entry => entry.CommandId);

        builder.Property(entry => entry.CommandId)
               .ValueGeneratedNever();
    }

    #endregion // IEntityTypeConfiguration
}