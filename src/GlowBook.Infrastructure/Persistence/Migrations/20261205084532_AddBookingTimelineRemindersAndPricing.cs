using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GlowBook.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddBookingTimelineRemindersAndPricing : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "DepositAmount",
                table: "ServiceOfferings",
                type: "numeric(10,2)",
                precision: 10,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "EstimatedExtras",
                table: "ServiceOfferings",
                type: "character varying(500)",
                maxLength: 500,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<bool>(
                name: "ReminderEmail",
                table: "NotificationPreferences",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<int>(
                name: "ReminderHoursBefore",
                table: "NotificationPreferences",
                type: "integer",
                nullable: false,
                defaultValue: 24);

            migrationBuilder.AddColumn<string[]>(
                name: "AddOnsSnapshot",
                table: "Bookings",
                type: "text[]",
                nullable: false,
                defaultValue: new string[0]);

            migrationBuilder.AddColumn<decimal>(
                name: "AddOnsTotalSnapshot",
                table: "Bookings",
                type: "numeric(10,2)",
                precision: 10,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "DepositAmountSnapshot",
                table: "Bookings",
                type: "numeric(10,2)",
                precision: 10,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "EstimatedExtrasSnapshot",
                table: "Bookings",
                type: "character varying(500)",
                maxLength: 500,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<decimal>(
                name: "EstimatedTotalSnapshot",
                table: "Bookings",
                type: "numeric(10,2)",
                precision: 10,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.CreateTable(
                name: "ServiceAddOns",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ServiceOfferingId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Price = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    DisplayOrder = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ServiceAddOns", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ServiceAddOns_ServiceOfferings_ServiceOfferingId",
                        column: x => x.ServiceOfferingId,
                        principalTable: "ServiceOfferings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.Sql("UPDATE \"Bookings\" SET \"EstimatedTotalSnapshot\" = \"PriceSnapshot\"");

            migrationBuilder.AddCheckConstraint(
                name: "CK_NotificationPreference_ReminderHours",
                table: "NotificationPreferences",
                sql: "\"ReminderHoursBefore\" IN (2, 24, 48)");

            migrationBuilder.CreateIndex(
                name: "IX_ServiceAddOns_ServiceOfferingId_DisplayOrder",
                table: "ServiceAddOns",
                columns: new[] { "ServiceOfferingId", "DisplayOrder" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ServiceAddOns");

            migrationBuilder.DropCheckConstraint(
                name: "CK_NotificationPreference_ReminderHours",
                table: "NotificationPreferences");

            migrationBuilder.DropColumn(
                name: "DepositAmount",
                table: "ServiceOfferings");

            migrationBuilder.DropColumn(
                name: "EstimatedExtras",
                table: "ServiceOfferings");

            migrationBuilder.DropColumn(
                name: "ReminderEmail",
                table: "NotificationPreferences");

            migrationBuilder.DropColumn(
                name: "ReminderHoursBefore",
                table: "NotificationPreferences");

            migrationBuilder.DropColumn(
                name: "AddOnsSnapshot",
                table: "Bookings");

            migrationBuilder.DropColumn(
                name: "AddOnsTotalSnapshot",
                table: "Bookings");

            migrationBuilder.DropColumn(
                name: "DepositAmountSnapshot",
                table: "Bookings");

            migrationBuilder.DropColumn(
                name: "EstimatedExtrasSnapshot",
                table: "Bookings");

            migrationBuilder.DropColumn(
                name: "EstimatedTotalSnapshot",
                table: "Bookings");
        }
    }
}
