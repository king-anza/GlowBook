using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GlowBook.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCustomerVoice : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CleanlinessRating",
                table: "Reviews",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CommunicationRating",
                table: "Reviews",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PhotoAccuracyRating",
                table: "Reviews",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ProfessionalismRating",
                table: "Reviews",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PunctualityRating",
                table: "Reviews",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ResultRating",
                table: "Reviews",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ValueRating",
                table: "Reviews",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "WouldBookAgain",
                table: "Reviews",
                type: "boolean",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ProductFeedback",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ReporterUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    Kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Category = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    IsAnonymous = table.Column<bool>(type: "boolean", nullable: false),
                    Details = table.Column<string>(type: "character varying(1500)", maxLength: 1500, nullable: false),
                    SearchTerm = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    City = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    MinimumPrice = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: true),
                    MaximumPrice = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: true),
                    AdminNote = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductFeedback", x => x.Id);
                    table.CheckConstraint("CK_ProductFeedback_PriceRange", "\"MinimumPrice\" IS NULL OR \"MaximumPrice\" IS NULL OR \"MinimumPrice\" <= \"MaximumPrice\"");
                    table.ForeignKey(
                        name: "FK_ProductFeedback_AspNetUsers_ReporterUserId",
                        column: x => x.ReporterUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Review_DimensionRatings",
                table: "Reviews",
                sql: "(\"ResultRating\" IS NULL OR \"ResultRating\" BETWEEN 1 AND 5) AND (\"ProfessionalismRating\" IS NULL OR \"ProfessionalismRating\" BETWEEN 1 AND 5) AND (\"PunctualityRating\" IS NULL OR \"PunctualityRating\" BETWEEN 1 AND 5) AND (\"CleanlinessRating\" IS NULL OR \"CleanlinessRating\" BETWEEN 1 AND 5) AND (\"ValueRating\" IS NULL OR \"ValueRating\" BETWEEN 1 AND 5) AND (\"CommunicationRating\" IS NULL OR \"CommunicationRating\" BETWEEN 1 AND 5) AND (\"PhotoAccuracyRating\" IS NULL OR \"PhotoAccuracyRating\" BETWEEN 1 AND 5)");

            migrationBuilder.CreateIndex(
                name: "IX_ProductFeedback_ReporterUserId",
                table: "ProductFeedback",
                column: "ReporterUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductFeedback_Status_Kind_CreatedAtUtc",
                table: "ProductFeedback",
                columns: new[] { "Status", "Kind", "CreatedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ProductFeedback");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Review_DimensionRatings",
                table: "Reviews");

            migrationBuilder.DropColumn(
                name: "CleanlinessRating",
                table: "Reviews");

            migrationBuilder.DropColumn(
                name: "CommunicationRating",
                table: "Reviews");

            migrationBuilder.DropColumn(
                name: "PhotoAccuracyRating",
                table: "Reviews");

            migrationBuilder.DropColumn(
                name: "ProfessionalismRating",
                table: "Reviews");

            migrationBuilder.DropColumn(
                name: "PunctualityRating",
                table: "Reviews");

            migrationBuilder.DropColumn(
                name: "ResultRating",
                table: "Reviews");

            migrationBuilder.DropColumn(
                name: "ValueRating",
                table: "Reviews");

            migrationBuilder.DropColumn(
                name: "WouldBookAgain",
                table: "Reviews");
        }
    }
}
