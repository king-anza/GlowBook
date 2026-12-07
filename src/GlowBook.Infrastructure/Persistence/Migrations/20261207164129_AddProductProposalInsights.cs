using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GlowBook.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddProductProposalInsights : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsPublic",
                table: "ProductFeedback",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "PublicSummary",
                table: "ProductFeedback",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PublicTitle",
                table: "ProductFeedback",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "InsightBacklogItems",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SourceFeedbackId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedByAdminUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Title = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    Evidence = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    Frequency = table.Column<int>(type: "integer", nullable: false),
                    AffectedSegment = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    BusinessValue = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    Effort = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    PrivacySafetyAssessment = table.Column<string>(type: "character varying(1500)", maxLength: 1500, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InsightBacklogItems", x => x.Id);
                    table.CheckConstraint("CK_InsightBacklogItem_Frequency", "\"Frequency\" > 0");
                    table.ForeignKey(
                        name: "FK_InsightBacklogItems_AspNetUsers_CreatedByAdminUserId",
                        column: x => x.CreatedByAdminUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InsightBacklogItems_ProductFeedback_SourceFeedbackId",
                        column: x => x.SourceFeedbackId,
                        principalTable: "ProductFeedback",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "ProductFeedbackVotes",
                columns: table => new
                {
                    ProductFeedbackId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductFeedbackVotes", x => new { x.ProductFeedbackId, x.UserId });
                    table.ForeignKey(
                        name: "FK_ProductFeedbackVotes_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ProductFeedbackVotes_ProductFeedback_ProductFeedbackId",
                        column: x => x.ProductFeedbackId,
                        principalTable: "ProductFeedback",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_InsightBacklogItems_CreatedAtUtc",
                table: "InsightBacklogItems",
                column: "CreatedAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_InsightBacklogItems_CreatedByAdminUserId",
                table: "InsightBacklogItems",
                column: "CreatedByAdminUserId");

            migrationBuilder.CreateIndex(
                name: "IX_InsightBacklogItems_SourceFeedbackId",
                table: "InsightBacklogItems",
                column: "SourceFeedbackId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductFeedbackVotes_UserId",
                table: "ProductFeedbackVotes",
                column: "UserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "InsightBacklogItems");

            migrationBuilder.DropTable(
                name: "ProductFeedbackVotes");

            migrationBuilder.DropColumn(
                name: "IsPublic",
                table: "ProductFeedback");

            migrationBuilder.DropColumn(
                name: "PublicSummary",
                table: "ProductFeedback");

            migrationBuilder.DropColumn(
                name: "PublicTitle",
                table: "ProductFeedback");
        }
    }
}
