using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GlowBook.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddRichProfessionalProfiles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "StaffMemberId",
                table: "PortfolioImages",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string[]>(
                name: "Tags",
                table: "PortfolioImages",
                type: "text[]",
                nullable: false,
                defaultValue: new string[0]);

            migrationBuilder.CreateIndex(
                name: "IX_PortfolioImages_StaffMemberId",
                table: "PortfolioImages",
                column: "StaffMemberId");

            migrationBuilder.AddForeignKey(
                name: "FK_PortfolioImages_StaffMembers_StaffMemberId",
                table: "PortfolioImages",
                column: "StaffMemberId",
                principalTable: "StaffMembers",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PortfolioImages_StaffMembers_StaffMemberId",
                table: "PortfolioImages");

            migrationBuilder.DropIndex(
                name: "IX_PortfolioImages_StaffMemberId",
                table: "PortfolioImages");

            migrationBuilder.DropColumn(
                name: "StaffMemberId",
                table: "PortfolioImages");

            migrationBuilder.DropColumn(
                name: "Tags",
                table: "PortfolioImages");
        }
    }
}
