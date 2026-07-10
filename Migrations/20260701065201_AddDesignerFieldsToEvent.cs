using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CampaignService.Migrations
{
    /// <inheritdoc />
    public partial class AddDesignerFieldsToEvent : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("ALTER TABLE \"Events\" ADD COLUMN IF NOT EXISTS \"DesignerImageUrl\" text");
            migrationBuilder.Sql("ALTER TABLE \"Events\" ADD COLUMN IF NOT EXISTS \"DesignerUploadedAt\" timestamp with time zone");
            migrationBuilder.Sql("ALTER TABLE \"Events\" ADD COLUMN IF NOT EXISTS \"DesignerUploadedBy\" text");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DesignerImageUrl",
                table: "Events");

            migrationBuilder.DropColumn(
                name: "DesignerUploadedAt",
                table: "Events");

            migrationBuilder.DropColumn(
                name: "DesignerUploadedBy",
                table: "Events");
        }
    }
}
