using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BlueMoon.API.Migrations
{
    /// <inheritdoc />
    public partial class UniqueHouseholdHeadAndPeriod : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_Residents_OneHeadPerHousehold",
                table: "Residents",
                column: "HouseholdId",
                unique: true,
                filter: "\"IsHouseholdHead\"");

            migrationBuilder.CreateIndex(
                name: "IX_Households_OneActivePerApartment",
                table: "Households",
                column: "ApartmentId",
                unique: true,
                filter: "\"IsActive\"");

            migrationBuilder.CreateIndex(
                name: "IX_FeeCollections_Month_Year",
                table: "FeeCollections",
                columns: new[] { "Month", "Year" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Residents_OneHeadPerHousehold",
                table: "Residents");

            migrationBuilder.DropIndex(
                name: "IX_Households_OneActivePerApartment",
                table: "Households");

            migrationBuilder.DropIndex(
                name: "IX_FeeCollections_Month_Year",
                table: "FeeCollections");
        }
    }
}
