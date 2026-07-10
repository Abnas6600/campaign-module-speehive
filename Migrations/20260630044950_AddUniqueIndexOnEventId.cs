using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CampaignService.Migrations
{
    /// <inheritdoc />
    public partial class AddUniqueIndexOnEventId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_Campaigns_EventId",
                table: "Campaigns",
                column: "EventId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Campaigns_EventId",
                table: "Campaigns");
        }
    }
}
