using System;

using Microsoft.EntityFrameworkCore.Migrations;

using Tsundoku.Data.Versioning;

#nullable disable

namespace Tsundoku.Data.Migrations;

/// <inheritdoc />
public partial class _20261224143406_AddOrders : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(name: "orders",
                                     columns: table => new
                                                       {
                                                           id = table.Column<Guid>(type: "uuid", nullable: false),
                                                           shop = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                                                           order_date = table.Column<DateOnly>(type: "date", nullable: false),
                                                           url = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: true),
                                                           order_number = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                                                           version = table.Column<long>(type: "bigint", nullable: false),
                                                           change_sequence = table.Column<long>(type: "bigint", nullable: false),
                                                           updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                                                           updated_by = table.Column<Guid>(type: "uuid", nullable: true),
                                                           is_deleted = table.Column<bool>(type: "boolean", nullable: false)
                                                       },
                                     constraints: table =>
                                                  {
                                                      table.PrimaryKey("pk_orders", x => x.id);
                                                  });

        migrationBuilder.CreateTable(name: "order_items",
                                     columns: table => new
                                                       {
                                                           id = table.Column<Guid>(type: "uuid", nullable: false),
                                                           order_id = table.Column<Guid>(type: "uuid", nullable: false),
                                                           volume_id = table.Column<Guid>(type: "uuid", nullable: false),
                                                           price = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: true),
                                                           expected_delivery_date = table.Column<DateOnly>(type: "date", nullable: true),
                                                           is_cancelled = table.Column<bool>(type: "boolean", nullable: false),
                                                           delivered_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                                                           version = table.Column<long>(type: "bigint", nullable: false),
                                                           change_sequence = table.Column<long>(type: "bigint", nullable: false),
                                                           updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                                                           updated_by = table.Column<Guid>(type: "uuid", nullable: true),
                                                           is_deleted = table.Column<bool>(type: "boolean", nullable: false)
                                                       },
                                     constraints: table =>
                                                  {
                                                      table.PrimaryKey("pk_order_items", x => x.id);
                                                      table.ForeignKey(name: "fk_order_items_orders_order_id",
                                                                       column: x => x.order_id,
                                                                       principalTable: "orders",
                                                                       principalColumn: "id");
                                                      table.ForeignKey(name: "fk_order_items_volumes_volume_id",
                                                                       column: x => x.volume_id,
                                                                       principalTable: "volumes",
                                                                       principalColumn: "id");
                                                  });

        migrationBuilder.CreateChangeSequenceTrigger("orders");
        migrationBuilder.CreateChangeSequenceTrigger("order_items");

        migrationBuilder.CreateIndex(name: "ix_order_items_change_sequence",
                                     table: "order_items",
                                     column: "change_sequence");

        migrationBuilder.CreateIndex(name: "ix_order_items_order_id",
                                     table: "order_items",
                                     column: "order_id");

        migrationBuilder.CreateIndex(name: "ix_order_items_volume_id",
                                     table: "order_items",
                                     column: "volume_id");

        migrationBuilder.CreateIndex(name: "ix_orders_change_sequence",
                                     table: "orders",
                                     column: "change_sequence");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropChangeSequenceTrigger("order_items");
        migrationBuilder.DropChangeSequenceTrigger("orders");

        migrationBuilder.DropTable(name: "order_items");

        migrationBuilder.DropTable(name: "orders");
    }
}