using System;

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Tsundoku.Data.Migrations;

/// <inheritdoc />
public partial class _20261231200947_AddAniListAccount : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(name: "ani_list_avatar_image_id",
                                         table: "app_users",
                                         type: "uuid",
                                         nullable: true);

        migrationBuilder.AddColumn<string>(name: "ani_list_token_encrypted",
                                           table: "app_users",
                                           type: "text",
                                           nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(name: "ani_list_token_expires_at",
                                                   table: "app_users",
                                                   type: "timestamp with time zone",
                                                   nullable: true);

        migrationBuilder.AddColumn<int>(name: "ani_list_user_id",
                                        table: "app_users",
                                        type: "integer",
                                        nullable: true);

        migrationBuilder.AddColumn<string>(name: "ani_list_user_name",
                                           table: "app_users",
                                           type: "character varying(100)",
                                           maxLength: 100,
                                           nullable: true);

        migrationBuilder.CreateIndex(name: "ix_app_users_ani_list_avatar_image_id",
                                     table: "app_users",
                                     column: "ani_list_avatar_image_id");

        migrationBuilder.AddForeignKey(name: "fk_app_users_cover_images_ani_list_avatar_image_id",
                                       table: "app_users",
                                       column: "ani_list_avatar_image_id",
                                       principalTable: "cover_images",
                                       principalColumn: "id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(name: "fk_app_users_cover_images_ani_list_avatar_image_id",
                                        table: "app_users");

        migrationBuilder.DropIndex(name: "ix_app_users_ani_list_avatar_image_id",
                                   table: "app_users");

        migrationBuilder.DropColumn(name: "ani_list_avatar_image_id",
                                    table: "app_users");

        migrationBuilder.DropColumn(name: "ani_list_token_encrypted",
                                    table: "app_users");

        migrationBuilder.DropColumn(name: "ani_list_token_expires_at",
                                    table: "app_users");

        migrationBuilder.DropColumn(name: "ani_list_user_id",
                                    table: "app_users");

        migrationBuilder.DropColumn(name: "ani_list_user_name",
                                    table: "app_users");
    }
}