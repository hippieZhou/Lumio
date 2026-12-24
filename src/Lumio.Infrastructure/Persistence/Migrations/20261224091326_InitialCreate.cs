using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Lumio.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261224091326_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ChannelGroups",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                Key = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                SortOrder = table.Column<int>(type: "INTEGER", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                IsDeleted = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ChannelGroups", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "EpgPrograms",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                ChannelTvgId = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                ChannelName = table.Column<string>(type: "TEXT", maxLength: 160, nullable: false),
                Title = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false),
                Description = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                StartTime = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                EndTime = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                IsDeleted = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EpgPrograms", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "PlaybackHistories",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                ChannelId = table.Column<Guid>(type: "TEXT", nullable: false),
                ChannelName = table.Column<string>(type: "TEXT", maxLength: 160, nullable: false),
                LineName = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                WatchedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                DurationSeconds = table.Column<int>(type: "INTEGER", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                IsDeleted = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PlaybackHistories", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "SubscriptionSources",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                Name = table.Column<string>(type: "TEXT", maxLength: 160, nullable: false),
                SourceUri = table.Column<string>(type: "TEXT", maxLength: 2048, nullable: false),
                RawContent = table.Column<string>(type: "TEXT", nullable: true),
                IsLocalFile = table.Column<bool>(type: "INTEGER", nullable: false),
                IsBuiltIn = table.Column<bool>(type: "INTEGER", nullable: false),
                ChannelCount = table.Column<int>(type: "INTEGER", nullable: false),
                LastSyncedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                SortOrder = table.Column<int>(type: "INTEGER", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                IsDeleted = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SubscriptionSources", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Channels",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                Name = table.Column<string>(type: "TEXT", maxLength: 160, nullable: false),
                ShortCode = table.Column<string>(type: "TEXT", maxLength: 12, nullable: false),
                BadgeColorHex = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                LogoUrl = table.Column<string>(type: "TEXT", maxLength: 512, nullable: true),
                StreamUrl = table.Column<string>(type: "TEXT", maxLength: 1024, nullable: false),
                BackupStreamsRaw = table.Column<string>(type: "TEXT", maxLength: 4000, nullable: true),
                TvgId = table.Column<string>(type: "TEXT", maxLength: 128, nullable: true),
                TvgName = table.Column<string>(type: "TEXT", maxLength: 160, nullable: true),
                Resolution = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                Fps = table.Column<int>(type: "INTEGER", nullable: false),
                LatencyMs = table.Column<int>(type: "INTEGER", nullable: false),
                IsFavorite = table.Column<bool>(type: "INTEGER", nullable: false),
                Is4KHdr = table.Column<bool>(type: "INTEGER", nullable: false),
                SortOrder = table.Column<int>(type: "INTEGER", nullable: false),
                GroupId = table.Column<Guid>(type: "TEXT", nullable: false),
                SubscriptionSourceId = table.Column<Guid>(type: "TEXT", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                IsDeleted = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Channels", x => x.Id);
                table.ForeignKey(
                    name: "FK_Channels_ChannelGroups_GroupId",
                    column: x => x.GroupId,
                    principalTable: "ChannelGroups",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_Channels_SubscriptionSources_SubscriptionSourceId",
                    column: x => x.SubscriptionSourceId,
                    principalTable: "SubscriptionSources",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_ChannelGroups_CreatedAt",
            table: "ChannelGroups",
            column: "CreatedAt");

        migrationBuilder.CreateIndex(
            name: "IX_ChannelGroups_IsDeleted",
            table: "ChannelGroups",
            column: "IsDeleted");

        migrationBuilder.CreateIndex(
            name: "IX_ChannelGroups_Key",
            table: "ChannelGroups",
            column: "Key");

        migrationBuilder.CreateIndex(
            name: "IX_ChannelGroups_UpdatedAt",
            table: "ChannelGroups",
            column: "UpdatedAt");

        migrationBuilder.CreateIndex(
            name: "IX_Channels_CreatedAt",
            table: "Channels",
            column: "CreatedAt");

        migrationBuilder.CreateIndex(
            name: "IX_Channels_GroupId",
            table: "Channels",
            column: "GroupId");

        migrationBuilder.CreateIndex(
            name: "IX_Channels_IsDeleted",
            table: "Channels",
            column: "IsDeleted");

        migrationBuilder.CreateIndex(
            name: "IX_Channels_SubscriptionSourceId",
            table: "Channels",
            column: "SubscriptionSourceId");

        migrationBuilder.CreateIndex(
            name: "IX_Channels_UpdatedAt",
            table: "Channels",
            column: "UpdatedAt");

        migrationBuilder.CreateIndex(
            name: "IX_EpgPrograms_ChannelTvgId_StartTime",
            table: "EpgPrograms",
            columns: new[] { "ChannelTvgId", "StartTime" });

        migrationBuilder.CreateIndex(
            name: "IX_EpgPrograms_CreatedAt",
            table: "EpgPrograms",
            column: "CreatedAt");

        migrationBuilder.CreateIndex(
            name: "IX_EpgPrograms_IsDeleted",
            table: "EpgPrograms",
            column: "IsDeleted");

        migrationBuilder.CreateIndex(
            name: "IX_EpgPrograms_UpdatedAt",
            table: "EpgPrograms",
            column: "UpdatedAt");

        migrationBuilder.CreateIndex(
            name: "IX_PlaybackHistories_CreatedAt",
            table: "PlaybackHistories",
            column: "CreatedAt");

        migrationBuilder.CreateIndex(
            name: "IX_PlaybackHistories_IsDeleted",
            table: "PlaybackHistories",
            column: "IsDeleted");

        migrationBuilder.CreateIndex(
            name: "IX_PlaybackHistories_UpdatedAt",
            table: "PlaybackHistories",
            column: "UpdatedAt");

        migrationBuilder.CreateIndex(
            name: "IX_PlaybackHistories_WatchedAt",
            table: "PlaybackHistories",
            column: "WatchedAt");

        migrationBuilder.CreateIndex(
            name: "IX_SubscriptionSources_CreatedAt",
            table: "SubscriptionSources",
            column: "CreatedAt");

        migrationBuilder.CreateIndex(
            name: "IX_SubscriptionSources_IsDeleted",
            table: "SubscriptionSources",
            column: "IsDeleted");

        migrationBuilder.CreateIndex(
            name: "IX_SubscriptionSources_SortOrder",
            table: "SubscriptionSources",
            column: "SortOrder");

        migrationBuilder.CreateIndex(
            name: "IX_SubscriptionSources_UpdatedAt",
            table: "SubscriptionSources",
            column: "UpdatedAt");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "Channels");

        migrationBuilder.DropTable(
            name: "EpgPrograms");

        migrationBuilder.DropTable(
            name: "PlaybackHistories");

        migrationBuilder.DropTable(
            name: "ChannelGroups");

        migrationBuilder.DropTable(
            name: "SubscriptionSources");
    }
}
