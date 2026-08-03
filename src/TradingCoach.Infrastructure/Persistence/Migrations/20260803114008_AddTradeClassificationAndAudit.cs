using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TradingCoach.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTradeClassificationAndAudit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_trade_tags_tags_tag_id",
                table: "trade_tags");

            migrationBuilder.AddColumn<bool>(
                name: "is_stale",
                table: "weekly_reviews",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "stale_reason",
                table: "weekly_reviews",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "stale_since",
                table: "weekly_reviews",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "classification_notes",
                table: "weekly_review_trade_snapshots",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "classification_notes_truncated",
                table: "weekly_review_trade_snapshots",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "journal_excerpt",
                table: "weekly_review_trade_snapshots",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "journal_excerpt_truncated",
                table: "weekly_review_trade_snapshots",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "mistakes_json",
                table: "weekly_review_trade_snapshots",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "notes",
                table: "weekly_review_trade_snapshots",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "notes_truncated",
                table: "weekly_review_trade_snapshots",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "tags_json",
                table: "weekly_review_trade_snapshots",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "classification_notes",
                table: "trades",
                type: "character varying(4000)",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "classification_updated_at",
                table: "trades",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "frozen_at",
                table: "trades",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "metadata_version",
                table: "trades",
                type: "uuid",
                nullable: false,
                defaultValueSql: "gen_random_uuid()");

            migrationBuilder.AddColumn<string>(
                name: "review_status",
                table: "trades",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "Unreviewed");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "reviewed_at",
                table: "trades",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "reviewed_by_user_id",
                table: "trades",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "trading_setup_id",
                table: "trades",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "deleted_at",
                table: "trade_journal_entries",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_deleted",
                table: "trade_journal_entries",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "is_active",
                table: "tags",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_archived",
                table: "tags",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "updated_at",
                table: "tags",
                type: "timestamp with time zone",
                nullable: false,
                defaultValueSql: "now()");

            migrationBuilder.Sql("UPDATE tags SET updated_at = created_at;");

            migrationBuilder.CreateTable(
                name: "trade_change_audits",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    trade_id = table.Column<Guid>(type: "uuid", nullable: false),
                    trading_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    change_type = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    changed_fields_json = table.Column<string>(type: "jsonb", nullable: false),
                    previous_values_json = table.Column<string>(type: "jsonb", nullable: true),
                    new_values_json = table.Column<string>(type: "jsonb", nullable: true),
                    reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_trade_change_audits", x => x.id);
                    table.ForeignKey(
                        name: "fk_trade_change_audits_identity_users_user_id",
                        column: x => x.user_id,
                        principalTable: "identity_users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_trade_change_audits_trades_trade_id",
                        column: x => x.trade_id,
                        principalTable: "trades",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "trading_mistakes",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    normalized_name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    category = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    default_severity = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    is_archived = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_trading_mistakes", x => x.id);
                    table.ForeignKey(
                        name: "fk_trading_mistakes_identity_users_user_id",
                        column: x => x.user_id,
                        principalTable: "identity_users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "trading_setups",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    normalized_name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    entry_model = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    confirmation_rules = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    invalidation_rules = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    targeting_rules = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    is_archived = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_trading_setups", x => x.id);
                    table.ForeignKey(
                        name: "fk_trading_setups_identity_users_user_id",
                        column: x => x.user_id,
                        principalTable: "identity_users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "trade_mistakes",
                columns: table => new
                {
                    trade_id = table.Column<Guid>(type: "uuid", nullable: false),
                    trading_mistake_id = table.Column<Guid>(type: "uuid", nullable: false),
                    severity = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_trade_mistakes", x => new { x.trade_id, x.trading_mistake_id });
                    table.ForeignKey(
                        name: "fk_trade_mistakes_trades_trade_id",
                        column: x => x.trade_id,
                        principalTable: "trades",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_trade_mistakes_trading_mistakes_trading_mistake_id",
                        column: x => x.trading_mistake_id,
                        principalTable: "trading_mistakes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_weekly_reviews_trading_account_id_is_stale",
                table: "weekly_reviews",
                columns: new[] { "trading_account_id", "is_stale" });

            migrationBuilder.CreateIndex(
                name: "ix_trades_classification_updated_at",
                table: "trades",
                column: "classification_updated_at");

            migrationBuilder.CreateIndex(
                name: "ix_trades_reviewed_by_user_id",
                table: "trades",
                column: "reviewed_by_user_id");

            migrationBuilder.CreateIndex(
                name: "ix_trades_trading_account_id_review_status",
                table: "trades",
                columns: new[] { "trading_account_id", "review_status" });

            migrationBuilder.CreateIndex(
                name: "ix_trades_trading_setup_id",
                table: "trades",
                column: "trading_setup_id");

            migrationBuilder.CreateIndex(
                name: "ix_trade_journal_entries_trade_id_is_deleted",
                table: "trade_journal_entries",
                columns: new[] { "trade_id", "is_deleted" });

            migrationBuilder.CreateIndex(
                name: "ix_tags_user_id_is_archived",
                table: "tags",
                columns: new[] { "user_id", "is_archived" });

            migrationBuilder.CreateIndex(
                name: "ix_trade_change_audits_trade_id_created_at",
                table: "trade_change_audits",
                columns: new[] { "trade_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_trade_change_audits_trading_account_id_created_at",
                table: "trade_change_audits",
                columns: new[] { "trading_account_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_trade_change_audits_user_id_created_at",
                table: "trade_change_audits",
                columns: new[] { "user_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_trade_mistakes_trading_mistake_id",
                table: "trade_mistakes",
                column: "trading_mistake_id");

            migrationBuilder.CreateIndex(
                name: "ix_trading_mistakes_user_id_category",
                table: "trading_mistakes",
                columns: new[] { "user_id", "category" });

            migrationBuilder.CreateIndex(
                name: "ix_trading_mistakes_user_id_is_archived",
                table: "trading_mistakes",
                columns: new[] { "user_id", "is_archived" });

            migrationBuilder.CreateIndex(
                name: "ix_trading_mistakes_user_id_normalized_name",
                table: "trading_mistakes",
                columns: new[] { "user_id", "normalized_name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_trading_setups_user_id_is_archived",
                table: "trading_setups",
                columns: new[] { "user_id", "is_archived" });

            migrationBuilder.CreateIndex(
                name: "ix_trading_setups_user_id_normalized_name",
                table: "trading_setups",
                columns: new[] { "user_id", "normalized_name" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "fk_trade_tags_tags_tag_id",
                table: "trade_tags",
                column: "tag_id",
                principalTable: "tags",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_trades_identity_users_reviewed_by_user_id",
                table: "trades",
                column: "reviewed_by_user_id",
                principalTable: "identity_users",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_trades_trading_setups_trading_setup_id",
                table: "trades",
                column: "trading_setup_id",
                principalTable: "trading_setups",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_trade_tags_tags_tag_id",
                table: "trade_tags");

            migrationBuilder.DropForeignKey(
                name: "fk_trades_identity_users_reviewed_by_user_id",
                table: "trades");

            migrationBuilder.DropForeignKey(
                name: "fk_trades_trading_setups_trading_setup_id",
                table: "trades");

            migrationBuilder.DropTable(
                name: "trade_change_audits");

            migrationBuilder.DropTable(
                name: "trade_mistakes");

            migrationBuilder.DropTable(
                name: "trading_setups");

            migrationBuilder.DropTable(
                name: "trading_mistakes");

            migrationBuilder.DropIndex(
                name: "ix_weekly_reviews_trading_account_id_is_stale",
                table: "weekly_reviews");

            migrationBuilder.DropIndex(
                name: "ix_trades_classification_updated_at",
                table: "trades");

            migrationBuilder.DropIndex(
                name: "ix_trades_reviewed_by_user_id",
                table: "trades");

            migrationBuilder.DropIndex(
                name: "ix_trades_trading_account_id_review_status",
                table: "trades");

            migrationBuilder.DropIndex(
                name: "ix_trades_trading_setup_id",
                table: "trades");

            migrationBuilder.DropIndex(
                name: "ix_trade_journal_entries_trade_id_is_deleted",
                table: "trade_journal_entries");

            migrationBuilder.DropIndex(
                name: "ix_tags_user_id_is_archived",
                table: "tags");

            migrationBuilder.DropColumn(
                name: "is_stale",
                table: "weekly_reviews");

            migrationBuilder.DropColumn(
                name: "stale_reason",
                table: "weekly_reviews");

            migrationBuilder.DropColumn(
                name: "stale_since",
                table: "weekly_reviews");

            migrationBuilder.DropColumn(
                name: "classification_notes",
                table: "weekly_review_trade_snapshots");

            migrationBuilder.DropColumn(
                name: "classification_notes_truncated",
                table: "weekly_review_trade_snapshots");

            migrationBuilder.DropColumn(
                name: "journal_excerpt",
                table: "weekly_review_trade_snapshots");

            migrationBuilder.DropColumn(
                name: "journal_excerpt_truncated",
                table: "weekly_review_trade_snapshots");

            migrationBuilder.DropColumn(
                name: "mistakes_json",
                table: "weekly_review_trade_snapshots");

            migrationBuilder.DropColumn(
                name: "notes",
                table: "weekly_review_trade_snapshots");

            migrationBuilder.DropColumn(
                name: "notes_truncated",
                table: "weekly_review_trade_snapshots");

            migrationBuilder.DropColumn(
                name: "tags_json",
                table: "weekly_review_trade_snapshots");

            migrationBuilder.DropColumn(
                name: "classification_notes",
                table: "trades");

            migrationBuilder.DropColumn(
                name: "classification_updated_at",
                table: "trades");

            migrationBuilder.DropColumn(
                name: "frozen_at",
                table: "trades");

            migrationBuilder.DropColumn(
                name: "metadata_version",
                table: "trades");

            migrationBuilder.DropColumn(
                name: "review_status",
                table: "trades");

            migrationBuilder.DropColumn(
                name: "reviewed_at",
                table: "trades");

            migrationBuilder.DropColumn(
                name: "reviewed_by_user_id",
                table: "trades");

            migrationBuilder.DropColumn(
                name: "trading_setup_id",
                table: "trades");

            migrationBuilder.DropColumn(
                name: "deleted_at",
                table: "trade_journal_entries");

            migrationBuilder.DropColumn(
                name: "is_deleted",
                table: "trade_journal_entries");

            migrationBuilder.DropColumn(
                name: "is_active",
                table: "tags");

            migrationBuilder.DropColumn(
                name: "is_archived",
                table: "tags");

            migrationBuilder.DropColumn(
                name: "updated_at",
                table: "tags");

            migrationBuilder.AddForeignKey(
                name: "fk_trade_tags_tags_tag_id",
                table: "trade_tags",
                column: "tag_id",
                principalTable: "tags",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
