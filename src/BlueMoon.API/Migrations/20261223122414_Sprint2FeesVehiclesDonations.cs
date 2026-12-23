using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace BlueMoon.API.Migrations
{
    /// <inheritdoc />
    public partial class Sprint2FeesVehiclesDonations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "EndDate",
                table: "Vehicles",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "StartDate",
                table: "Vehicles",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<string>(
                name: "Code",
                table: "FeeCategories",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateTable(
                name: "DonationCampaigns",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    FeeCategoryId = table.Column<int>(type: "integer", nullable: false),
                    Name = table.Column<string>(type: "text", nullable: false),
                    Purpose = table.Column<string>(type: "text", nullable: false),
                    StartDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    EndDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsClosed = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DonationCampaigns", x => x.Id);
                    table.CheckConstraint("CK_DonationCampaigns_Dates", "\"EndDate\" >= \"StartDate\"");
                    table.ForeignKey(
                        name: "FK_DonationCampaigns_FeeCategories_FeeCategoryId",
                        column: x => x.FeeCategoryId,
                        principalTable: "FeeCategories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FeePrices",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    FeeCategoryId = table.Column<int>(type: "integer", nullable: false),
                    UnitPrice = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    EffectiveFrom = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedByUserId = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FeePrices", x => x.Id);
                    table.CheckConstraint("CK_FeePrices_UnitPrice", "\"UnitPrice\" >= 0");
                    table.ForeignKey(
                        name: "FK_FeePrices_FeeCategories_FeeCategoryId",
                        column: x => x.FeeCategoryId,
                        principalTable: "FeeCategories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_FeePrices_Users_CreatedByUserId",
                        column: x => x.CreatedByUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Donations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    CampaignId = table.Column<int>(type: "integer", nullable: false),
                    ApartmentId = table.Column<int>(type: "integer", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    DonatedOn = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    PaymentMethod = table.Column<string>(type: "text", nullable: false),
                    Note = table.Column<string>(type: "text", nullable: true),
                    ReceivedByUserId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Donations", x => x.Id);
                    table.CheckConstraint("CK_Donations_Amount", "\"Amount\" > 0");
                    table.ForeignKey(
                        name: "FK_Donations_Apartments_ApartmentId",
                        column: x => x.ApartmentId,
                        principalTable: "Apartments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Donations_DonationCampaigns_CampaignId",
                        column: x => x.CampaignId,
                        principalTable: "DonationCampaigns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Donations_Users_ReceivedByUserId",
                        column: x => x.ReceivedByUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            // Chuyển dữ liệu v1.0 sang cấu trúc mới TRƯỚC khi bỏ cột cũ
            migrationBuilder.Sql("""
                UPDATE "FeeCategories" SET
                    "Code" = 'KT' || lpad("Id"::text, 4, '0'),
                    "CalculationMethod" = CASE
                        WHEN NOT "IsMandatory" THEN 'Voluntary'
                        WHEN "CalculationMethod" IN ('Fixed', 'PerArea', 'PerResident') THEN "CalculationMethod"
                        ELSE 'Fixed' END;

                INSERT INTO "FeePrices" ("FeeCategoryId", "UnitPrice", "EffectiveFrom", "CreatedAt")
                SELECT "Id", "UnitPrice", TIMESTAMPTZ '2000-01-01 00:00:00+00', now() FROM "FeeCategories";

                UPDATE "Vehicles" SET
                    "StartDate" = TIMESTAMPTZ '2000-01-01 00:00:00+00',
                    "LicensePlate" = upper(regexp_replace("LicensePlate", '[^[:alnum:]]', '', 'g')),
                    "EndDate" = CASE WHEN "IsActive" THEN NULL
                        ELSE date_trunc('day', now() AT TIME ZONE 'UTC') AT TIME ZONE 'UTC' END;
                """);

            migrationBuilder.DropColumn(
                name: "IsActive",
                table: "Vehicles");

            migrationBuilder.DropColumn(
                name: "UnitPrice",
                table: "FeeCategories");

            migrationBuilder.CreateIndex(
                name: "IX_Vehicles_LicensePlate",
                table: "Vehicles",
                column: "LicensePlate",
                unique: true,
                filter: "\"EndDate\" IS NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Vehicles_Dates",
                table: "Vehicles",
                sql: "\"EndDate\" IS NULL OR \"EndDate\" >= \"StartDate\"");

            migrationBuilder.CreateIndex(
                name: "IX_FeeCategories_Code",
                table: "FeeCategories",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DonationCampaigns_FeeCategoryId",
                table: "DonationCampaigns",
                column: "FeeCategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_Donations_ApartmentId",
                table: "Donations",
                column: "ApartmentId");

            migrationBuilder.CreateIndex(
                name: "IX_Donations_CampaignId",
                table: "Donations",
                column: "CampaignId");

            migrationBuilder.CreateIndex(
                name: "IX_Donations_ReceivedByUserId",
                table: "Donations",
                column: "ReceivedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_FeePrices_CreatedByUserId",
                table: "FeePrices",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_FeePrices_FeeCategoryId_EffectiveFrom",
                table: "FeePrices",
                columns: new[] { "FeeCategoryId", "EffectiveFrom" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                table: "Vehicles",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "UnitPrice",
                table: "FeeCategories",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.Sql("""
                UPDATE "Vehicles" SET "IsActive" = "EndDate" IS NULL;
                UPDATE "FeeCategories" c SET "UnitPrice" = COALESCE((
                    SELECT p."UnitPrice" FROM "FeePrices" p
                    WHERE p."FeeCategoryId" = c."Id" AND p."EffectiveFrom" <= now()
                    ORDER BY p."EffectiveFrom" DESC, p."Id" DESC LIMIT 1), 0);
                """);

            migrationBuilder.DropTable(
                name: "Donations");

            migrationBuilder.DropTable(
                name: "FeePrices");

            migrationBuilder.DropTable(
                name: "DonationCampaigns");

            migrationBuilder.DropIndex(
                name: "IX_Vehicles_LicensePlate",
                table: "Vehicles");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Vehicles_Dates",
                table: "Vehicles");

            migrationBuilder.DropIndex(
                name: "IX_FeeCategories_Code",
                table: "FeeCategories");

            migrationBuilder.DropColumn(
                name: "EndDate",
                table: "Vehicles");

            migrationBuilder.DropColumn(
                name: "StartDate",
                table: "Vehicles");

            migrationBuilder.DropColumn(
                name: "Code",
                table: "FeeCategories");
        }
    }
}
