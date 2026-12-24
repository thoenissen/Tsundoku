using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Tsundoku.Data.Entities;
using Tsundoku.Shared.Features.Orders;

namespace Tsundoku.Data.Configurations;

/// <summary>
/// Database configuration of <see cref="Order"/>
/// </summary>
public sealed class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    #region IEntityTypeConfiguration

    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.Property(order => order.Shop)
               .HasMaxLength(OrderLimits.ShopLength);

        builder.Property(order => order.Url)
               .HasMaxLength(OrderLimits.UrlLength);

        builder.Property(order => order.OrderNumber)
               .HasMaxLength(OrderLimits.OrderNumberLength);
    }

    #endregion // IEntityTypeConfiguration
}