using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GlowBook.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddProviderVoiceAndBookingSurveys : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "BusinessId",
                table: "ProductFeedback",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "PostBookingSurveys",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BookingId = table.Column<Guid>(type: "uuid", nullable: false),
                    CustomerUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Variant = table.Column<int>(type: "integer", nullable: false),
                    DiscoverySource = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    PriceExperience = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    ProviderChoiceReason = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    BookingHesitation = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    NextDesiredService = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PostBookingSurveys", x => x.Id);
                    table.CheckConstraint("CK_PostBookingSurvey_Variant", "\"Variant\" BETWEEN 1 AND 2");
                    table.ForeignKey(
                        name: "FK_PostBookingSurveys_AspNetUsers_CustomerUserId",
                        column: x => x.CustomerUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PostBookingSurveys_Bookings_BookingId",
                        column: x => x.BookingId,
                        principalTable: "Bookings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ProductFeedback_BusinessId",
                table: "ProductFeedback",
                column: "BusinessId");

            migrationBuilder.CreateIndex(
                name: "IX_PostBookingSurveys_BookingId",
                table: "PostBookingSurveys",
                column: "BookingId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PostBookingSurveys_CustomerUserId_CreatedAtUtc",
                table: "PostBookingSurveys",
                columns: new[] { "CustomerUserId", "CreatedAtUtc" });

            migrationBuilder.AddForeignKey(
                name: "FK_ProductFeedback_Businesses_BusinessId",
                table: "ProductFeedback",
                column: "BusinessId",
                principalTable: "Businesses",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ProductFeedback_Businesses_BusinessId",
                table: "ProductFeedback");

            migrationBuilder.DropTable(
                name: "PostBookingSurveys");

            migrationBuilder.DropIndex(
                name: "IX_ProductFeedback_BusinessId",
                table: "ProductFeedback");

            migrationBuilder.DropColumn(
                name: "BusinessId",
                table: "ProductFeedback");
        }
    }
}
