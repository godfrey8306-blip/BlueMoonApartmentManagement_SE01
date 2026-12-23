using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BlueMoon.API.Migrations
{
    /// <inheritdoc />
    public partial class EnforcePaidAmountRange : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddCheckConstraint(
                name: "CK_FeeCharges_PaidAmount",
                table: "FeeCharges",
                sql: "\"PaidAmount\" >= 0 AND \"PaidAmount\" <= \"Amount\"");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_FeeCharges_PaidAmount",
                table: "FeeCharges");
        }
    }
}
