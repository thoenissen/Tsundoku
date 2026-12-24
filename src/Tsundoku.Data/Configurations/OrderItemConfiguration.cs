using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Tsundoku.Data.Entities;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Data.Configurations;

/// <summary>
/// Database configuration of <see cref="OrderItem"/>
/// </summary>
public sealed class OrderItemConfiguration : IEntityTypeConfiguration<OrderItem>
{
    #region IEntityTypeConfiguration

    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<OrderItem> builder)
    {
        builder.Property(item => item.Price)
               .HasPrecision(VolumeLimits.ListPricePrecision, VolumeLimits.ListPriceScale);

        builder.HasOne<Order>()
               .WithMany()
               .HasForeignKey(item => item.OrderId);

        builder.HasOne<Volume>()
               .WithMany()
               .HasForeignKey(item => item.VolumeId);
    }

    #endregion // IEntityTypeConfiguration
}