using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuietShelf.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AppSettings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    AllowNetworkLookups = table.Column<bool>(type: "INTEGER", nullable: false),
                    AllowDoesItPlayLookup = table.Column<bool>(type: "INTEGER", nullable: false),
                    AllowMetadataLookup = table.Column<bool>(type: "INTEGER", nullable: false),
                    PromptBeforeEveryNetworkRequest = table.Column<bool>(type: "INTEGER", nullable: false),
                    WarnOnDuplicateBarcode = table.Column<bool>(type: "INTEGER", nullable: false),
                    Theme = table.Column<int>(type: "INTEGER", nullable: false),
                    RowDensity = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    VisibleColumnsJson = table.Column<string>(type: "TEXT", maxLength: 4000, nullable: true),
                    UpdatedUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppSettings", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "GameTitles",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Title = table.Column<string>(type: "TEXT", maxLength: 300, nullable: false, collation: "NOCASE"),
                    Platform = table.Column<int>(type: "INTEGER", nullable: false),
                    Edition = table.Column<string>(type: "TEXT", maxLength: 120, nullable: false),
                    RegionRating = table.Column<string>(type: "TEXT", maxLength: 80, nullable: true),
                    Barcode = table.Column<string>(type: "TEXT", maxLength: 32, nullable: true),
                    ReleaseDate = table.Column<DateOnly>(type: "TEXT", nullable: true),
                    Description = table.Column<string>(type: "TEXT", maxLength: 4000, nullable: true),
                    CoverArtFileName = table.Column<string>(type: "TEXT", maxLength: 260, nullable: true),
                    PlayerCount = table.Column<string>(type: "TEXT", maxLength: 80, nullable: true),
                    SinglePlayer = table.Column<int>(type: "INTEGER", nullable: false),
                    MultiplayerMode = table.Column<int>(type: "INTEGER", nullable: false),
                    OnlineOnly = table.Column<int>(type: "INTEGER", nullable: false),
                    OfflinePlayable = table.Column<int>(type: "INTEGER", nullable: false),
                    DownloadOrPatchRequired = table.Column<int>(type: "INTEGER", nullable: false),
                    AccountRequired = table.Column<int>(type: "INTEGER", nullable: false),
                    FormatIntegrity = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    DlcVoucherStatus = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    TrophyAchievementNotes = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                    BackwardCompatibilityNotes = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                    PreservationNotes = table.Column<string>(type: "TEXT", maxLength: 4000, nullable: true),
                    DataSource = table.Column<int>(type: "INTEGER", nullable: false),
                    DoesItPlayChecked = table.Column<bool>(type: "INTEGER", nullable: false),
                    LastVerifiedDate = table.Column<DateOnly>(type: "TEXT", nullable: true),
                    CreatedUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    UpdatedUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GameTitles", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Tags",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Name = table.Column<string>(type: "TEXT", maxLength: 80, nullable: false, collation: "NOCASE")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Tags", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PhysicalCopies",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    GameTitleId = table.Column<int>(type: "INTEGER", nullable: false),
                    OwnershipStatus = table.Column<int>(type: "INTEGER", nullable: false),
                    CopyPurpose = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    MediaRevision = table.Column<string>(type: "TEXT", maxLength: 120, nullable: true),
                    HasMedia = table.Column<bool>(type: "INTEGER", nullable: false),
                    HasCase = table.Column<bool>(type: "INTEGER", nullable: false),
                    HasCoverArt = table.Column<bool>(type: "INTEGER", nullable: false),
                    HasManual = table.Column<bool>(type: "INTEGER", nullable: false),
                    HasInserts = table.Column<bool>(type: "INTEGER", nullable: false),
                    Condition = table.Column<int>(type: "INTEGER", nullable: false),
                    PurchaseDate = table.Column<DateOnly>(type: "TEXT", nullable: true),
                    PurchaseStore = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    PricePaidCents = table.Column<int>(type: "INTEGER", nullable: true),
                    PurchaseNotes = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                    PlayStatus = table.Column<int>(type: "INTEGER", nullable: false),
                    CopyNotes = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: true),
                    CreatedUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    UpdatedUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PhysicalCopies", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PhysicalCopies_GameTitles_GameTitleId",
                        column: x => x.GameTitleId,
                        principalTable: "GameTitles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PhysicalCopyTags",
                columns: table => new
                {
                    PhysicalCopyId = table.Column<int>(type: "INTEGER", nullable: false),
                    TagId = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PhysicalCopyTags", x => new { x.PhysicalCopyId, x.TagId });
                    table.ForeignKey(
                        name: "FK_PhysicalCopyTags_PhysicalCopies_PhysicalCopyId",
                        column: x => x.PhysicalCopyId,
                        principalTable: "PhysicalCopies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PhysicalCopyTags_Tags_TagId",
                        column: x => x.TagId,
                        principalTable: "Tags",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_GameTitles_Barcode",
                table: "GameTitles",
                column: "Barcode");

            migrationBuilder.CreateIndex(
                name: "IX_GameTitles_Platform",
                table: "GameTitles",
                column: "Platform");

            migrationBuilder.CreateIndex(
                name: "IX_GameTitles_Title",
                table: "GameTitles",
                column: "Title");

            migrationBuilder.CreateIndex(
                name: "IX_GameTitles_Title_Platform",
                table: "GameTitles",
                columns: new[] { "Title", "Platform" });

            migrationBuilder.CreateIndex(
                name: "IX_PhysicalCopies_GameTitleId",
                table: "PhysicalCopies",
                column: "GameTitleId");

            migrationBuilder.CreateIndex(
                name: "IX_PhysicalCopies_OwnershipStatus",
                table: "PhysicalCopies",
                column: "OwnershipStatus");

            migrationBuilder.CreateIndex(
                name: "IX_PhysicalCopies_PlayStatus",
                table: "PhysicalCopies",
                column: "PlayStatus");

            migrationBuilder.CreateIndex(
                name: "IX_PhysicalCopyTags_TagId",
                table: "PhysicalCopyTags",
                column: "TagId");

            migrationBuilder.CreateIndex(
                name: "IX_Tags_Name",
                table: "Tags",
                column: "Name",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AppSettings");

            migrationBuilder.DropTable(
                name: "PhysicalCopyTags");

            migrationBuilder.DropTable(
                name: "PhysicalCopies");

            migrationBuilder.DropTable(
                name: "Tags");

            migrationBuilder.DropTable(
                name: "GameTitles");
        }
    }
}
