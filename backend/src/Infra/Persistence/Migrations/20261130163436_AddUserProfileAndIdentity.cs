using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infra.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddUserProfileAndIdentity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "identity_id",
                table: "users",
                type: "uuid",
                nullable: true);

            // Users that already exist (including seeded ones) become sellers, the most restricted profile.
            // The default exists only to fill those rows: the application always sends a profile.
            migrationBuilder.AddColumn<string>(
                name: "profile",
                table: "users",
                type: "character varying(8)",
                maxLength: 8,
                nullable: false,
                defaultValue: "seller");

            migrationBuilder.Sql("ALTER TABLE users ALTER COLUMN profile DROP DEFAULT;");

            migrationBuilder.CreateIndex(
                name: "ux_users_identity_id",
                table: "users",
                column: "identity_id",
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_users_profile",
                table: "users",
                sql: "profile IN ('master', 'manager', 'buyer', 'seller')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ux_users_identity_id",
                table: "users");

            migrationBuilder.DropCheckConstraint(
                name: "ck_users_profile",
                table: "users");

            migrationBuilder.DropColumn(
                name: "identity_id",
                table: "users");

            migrationBuilder.DropColumn(
                name: "profile",
                table: "users");
        }
    }
}
