using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CalFit.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddUsdaNutritionAndScanIdentity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "NutritionJson",
                table: "Meals",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ScanId",
                table: "Meals",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Meals_UserId_ScanId",
                table: "Meals",
                columns: new[] { "UserId", "ScanId" },
                unique: true,
                filter: "[ScanId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Meals_UserId_ScanId",
                table: "Meals");

            migrationBuilder.DropColumn(
                name: "NutritionJson",
                table: "Meals");

            migrationBuilder.DropColumn(
                name: "ScanId",
                table: "Meals");
        }
    }
}
