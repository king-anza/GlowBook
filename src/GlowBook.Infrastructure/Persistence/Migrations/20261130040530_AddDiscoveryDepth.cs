using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GlowBook.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddDiscoveryDepth : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CuratedDiscoveryCollections",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Title = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Description = table.Column<string>(type: "character varying(240)", maxLength: 240, nullable: false),
                    Slug = table.Column<string>(type: "character varying(90)", maxLength: 90, nullable: false),
                    StartsAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    EndsAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedByAdminUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CuratedDiscoveryCollections", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CuratedDiscoveryCollections_AspNetUsers_CreatedByAdminUserId",
                        column: x => x.CreatedByAdminUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RecentlyViewedBusinesses",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    BusinessId = table.Column<Guid>(type: "uuid", nullable: false),
                    ViewedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RecentlyViewedBusinesses", x => new { x.UserId, x.BusinessId });
                    table.ForeignKey(
                        name: "FK_RecentlyViewedBusinesses_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_RecentlyViewedBusinesses_Businesses_BusinessId",
                        column: x => x.BusinessId,
                        principalTable: "Businesses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SavedBusinesses",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    BusinessId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SavedBusinesses", x => new { x.UserId, x.BusinessId });
                    table.ForeignKey(
                        name: "FK_SavedBusinesses_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SavedBusinesses_Businesses_BusinessId",
                        column: x => x.BusinessId,
                        principalTable: "Businesses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "CuratedDiscoveryCollectionBusinesses",
                columns: table => new
                {
                    CollectionId = table.Column<Guid>(type: "uuid", nullable: false),
                    BusinessId = table.Column<Guid>(type: "uuid", nullable: false),
                    DisplayOrder = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CuratedDiscoveryCollectionBusinesses", x => new { x.CollectionId, x.BusinessId });
                    table.ForeignKey(
                        name: "FK_CuratedDiscoveryCollectionBusinesses_Businesses_BusinessId",
                        column: x => x.BusinessId,
                        principalTable: "Businesses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_CuratedDiscoveryCollectionBusinesses_CuratedDiscoveryCollec~",
                        column: x => x.CollectionId,
                        principalTable: "CuratedDiscoveryCollections",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CuratedDiscoveryCollectionBusinesses_BusinessId",
                table: "CuratedDiscoveryCollectionBusinesses",
                column: "BusinessId");

            migrationBuilder.CreateIndex(
                name: "IX_CuratedDiscoveryCollectionBusinesses_CollectionId_DisplayOr~",
                table: "CuratedDiscoveryCollectionBusinesses",
                columns: new[] { "CollectionId", "DisplayOrder" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CuratedDiscoveryCollections_CreatedByAdminUserId",
                table: "CuratedDiscoveryCollections",
                column: "CreatedByAdminUserId");

            migrationBuilder.CreateIndex(
                name: "IX_CuratedDiscoveryCollections_IsActive_StartsAtUtc_EndsAtUtc",
                table: "CuratedDiscoveryCollections",
                columns: new[] { "IsActive", "StartsAtUtc", "EndsAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_CuratedDiscoveryCollections_Slug",
                table: "CuratedDiscoveryCollections",
                column: "Slug",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RecentlyViewedBusinesses_BusinessId",
                table: "RecentlyViewedBusinesses",
                column: "BusinessId");

            migrationBuilder.CreateIndex(
                name: "IX_RecentlyViewedBusinesses_UserId_ViewedAtUtc",
                table: "RecentlyViewedBusinesses",
                columns: new[] { "UserId", "ViewedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_SavedBusinesses_BusinessId",
                table: "SavedBusinesses",
                column: "BusinessId");

            migrationBuilder.CreateIndex(
                name: "IX_SavedBusinesses_UserId_CreatedAtUtc",
                table: "SavedBusinesses",
                columns: new[] { "UserId", "CreatedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CuratedDiscoveryCollectionBusinesses");

            migrationBuilder.DropTable(
                name: "RecentlyViewedBusinesses");

            migrationBuilder.DropTable(
                name: "SavedBusinesses");

            migrationBuilder.DropTable(
                name: "CuratedDiscoveryCollections");
        }
    }
}
