using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TradingCoach.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialTradingJournalSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "agent_runs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    agent_type = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    related_entity_id = table.Column<Guid>(type: "uuid", nullable: true),
                    model = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    prompt_version = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    input_hash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    input_tokens = table.Column<int>(type: "integer", nullable: true),
                    output_tokens = table.Column<int>(type: "integer", nullable: true),
                    estimated_cost = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: true),
                    error_message = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: true),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_agent_runs", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "tags",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    normalized_name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_tags", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "trading_accounts",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    broker = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    external_account_id = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    account_type = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    starting_balance = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_trading_accounts", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "import_batches",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    trading_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    source = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    original_file_name = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: false),
                    file_hash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    total_rows = table.Column<int>(type: "integer", nullable: false),
                    imported_rows = table.Column<int>(type: "integer", nullable: false),
                    skipped_rows = table.Column<int>(type: "integer", nullable: false),
                    failed_rows = table.Column<int>(type: "integer", nullable: false),
                    error_summary = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_import_batches", x => x.id);
                    table.CheckConstraint("ck_import_batches_counters_non_negative", "total_rows >= 0 AND imported_rows >= 0 AND skipped_rows >= 0 AND failed_rows >= 0");
                    table.ForeignKey(
                        name: "fk_import_batches_trading_accounts_trading_account_id",
                        column: x => x.trading_account_id,
                        principalTable: "trading_accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "trades",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    trading_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    instrument = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    contract_symbol = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: true),
                    direction = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    opened_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    closed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    initial_stop_price = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: true),
                    planned_target_price = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: true),
                    planned_risk_amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    gross_profit_loss = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    net_profit_loss = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    commission = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    fees = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    r_multiple = table.Column<decimal>(type: "numeric(10,4)", precision: 10, scale: 4, nullable: true),
                    session = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    higher_timeframe_bias = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    followed_trading_plan = table.Column<bool>(type: "boolean", nullable: false),
                    setup_name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    notes = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_trades", x => x.id);
                    table.ForeignKey(
                        name: "fk_trades_trading_accounts_trading_account_id",
                        column: x => x.trading_account_id,
                        principalTable: "trading_accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "weekly_reviews",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    trading_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    week_start_date = table.Column<DateOnly>(type: "date", nullable: false),
                    week_end_date = table.Column<DateOnly>(type: "date", nullable: false),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    trade_count = table.Column<int>(type: "integer", nullable: false),
                    net_profit_loss = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    win_rate = table.Column<decimal>(type: "numeric(10,4)", precision: 10, scale: 4, nullable: true),
                    profit_factor = table.Column<decimal>(type: "numeric(10,4)", precision: 10, scale: 4, nullable: true),
                    expectancy = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    average_r_multiple = table.Column<decimal>(type: "numeric(10,4)", precision: 10, scale: 4, nullable: true),
                    maximum_drawdown = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    performance_score = table.Column<int>(type: "integer", nullable: true),
                    summary = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: true),
                    strongest_setup = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    weakest_setup = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    recommended_focus = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    risk_recommendation = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    raw_analysis_json = table.Column<string>(type: "jsonb", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_weekly_reviews", x => x.id);
                    table.CheckConstraint("ck_weekly_reviews_date_range", "week_end_date >= week_start_date");
                    table.CheckConstraint("ck_weekly_reviews_performance_score", "performance_score IS NULL OR performance_score BETWEEN 0 AND 100");
                    table.ForeignKey(
                        name: "fk_weekly_reviews_trading_accounts_trading_account_id",
                        column: x => x.trading_account_id,
                        principalTable: "trading_accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "trade_executions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    trade_id = table.Column<Guid>(type: "uuid", nullable: false),
                    external_execution_id = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    side = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    price = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false),
                    quantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    executed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    commission = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    fees = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    execution_type = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_trade_executions", x => x.id);
                    table.CheckConstraint("ck_trade_executions_costs_non_negative", "commission >= 0 AND fees >= 0");
                    table.CheckConstraint("ck_trade_executions_price_positive", "price > 0");
                    table.CheckConstraint("ck_trade_executions_quantity_positive", "quantity > 0");
                    table.ForeignKey(
                        name: "fk_trade_executions_trades_trade_id",
                        column: x => x.trade_id,
                        principalTable: "trades",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "trade_journal_entries",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    trade_id = table.Column<Guid>(type: "uuid", nullable: false),
                    entry_type = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    emotion = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    confidence_score = table.Column<int>(type: "integer", nullable: true),
                    discipline_score = table.Column<int>(type: "integer", nullable: true),
                    content = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_trade_journal_entries", x => x.id);
                    table.CheckConstraint("ck_trade_journal_entries_confidence_score", "confidence_score IS NULL OR confidence_score BETWEEN 1 AND 10");
                    table.CheckConstraint("ck_trade_journal_entries_discipline_score", "discipline_score IS NULL OR discipline_score BETWEEN 1 AND 10");
                    table.ForeignKey(
                        name: "fk_trade_journal_entries_trades_trade_id",
                        column: x => x.trade_id,
                        principalTable: "trades",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "trade_screenshots",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    trade_id = table.Column<Guid>(type: "uuid", nullable: false),
                    screenshot_type = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    storage_path = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: false),
                    original_file_name = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: true),
                    content_type = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    file_size = table.Column<long>(type: "bigint", nullable: true),
                    description = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_trade_screenshots", x => x.id);
                    table.CheckConstraint("ck_trade_screenshots_file_size_non_negative", "file_size IS NULL OR file_size >= 0");
                    table.ForeignKey(
                        name: "fk_trade_screenshots_trades_trade_id",
                        column: x => x.trade_id,
                        principalTable: "trades",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "trade_tags",
                columns: table => new
                {
                    trade_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tag_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_trade_tags", x => new { x.trade_id, x.tag_id });
                    table.ForeignKey(
                        name: "fk_trade_tags_tags_tag_id",
                        column: x => x.tag_id,
                        principalTable: "tags",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_trade_tags_trades_trade_id",
                        column: x => x.trade_id,
                        principalTable: "trades",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "weekly_review_findings",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    weekly_review_id = table.Column<Guid>(type: "uuid", nullable: false),
                    finding_type = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    severity = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    description = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: false),
                    recommendation = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_weekly_review_findings", x => x.id);
                    table.ForeignKey(
                        name: "fk_weekly_review_findings_weekly_reviews_weekly_review_id",
                        column: x => x.weekly_review_id,
                        principalTable: "weekly_reviews",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "weekly_review_trade_references",
                columns: table => new
                {
                    weekly_review_finding_id = table.Column<Guid>(type: "uuid", nullable: false),
                    trade_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_weekly_review_trade_references", x => new { x.weekly_review_finding_id, x.trade_id });
                    table.ForeignKey(
                        name: "fk_weekly_review_trade_references_trades_trade_id",
                        column: x => x.trade_id,
                        principalTable: "trades",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_weekly_review_trade_references_weekly_review_findings_weekl",
                        column: x => x.weekly_review_finding_id,
                        principalTable: "weekly_review_findings",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_agent_runs_agent_type_created_at",
                table: "agent_runs",
                columns: new[] { "agent_type", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_agent_runs_related_entity_id",
                table: "agent_runs",
                column: "related_entity_id");

            migrationBuilder.CreateIndex(
                name: "ix_import_batches_trading_account_id_created_at",
                table: "import_batches",
                columns: new[] { "trading_account_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_import_batches_trading_account_id_file_hash",
                table: "import_batches",
                columns: new[] { "trading_account_id", "file_hash" },
                unique: true,
                filter: "file_hash IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_tags_user_id_normalized_name",
                table: "tags",
                columns: new[] { "user_id", "normalized_name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_trade_executions_trade_id_executed_at",
                table: "trade_executions",
                columns: new[] { "trade_id", "executed_at" });

            migrationBuilder.CreateIndex(
                name: "ix_trade_executions_trade_id_external_execution_id",
                table: "trade_executions",
                columns: new[] { "trade_id", "external_execution_id" },
                unique: true,
                filter: "external_execution_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_trade_journal_entries_trade_id_created_at",
                table: "trade_journal_entries",
                columns: new[] { "trade_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_trade_screenshots_trade_id_created_at",
                table: "trade_screenshots",
                columns: new[] { "trade_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_trade_tags_tag_id",
                table: "trade_tags",
                column: "tag_id");

            migrationBuilder.CreateIndex(
                name: "ix_trades_instrument_opened_at",
                table: "trades",
                columns: new[] { "instrument", "opened_at" });

            migrationBuilder.CreateIndex(
                name: "ix_trades_trading_account_id_opened_at",
                table: "trades",
                columns: new[] { "trading_account_id", "opened_at" });

            migrationBuilder.CreateIndex(
                name: "ix_trading_accounts_broker_external_account_id",
                table: "trading_accounts",
                columns: new[] { "broker", "external_account_id" },
                unique: true,
                filter: "external_account_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_trading_accounts_user_id_name",
                table: "trading_accounts",
                columns: new[] { "user_id", "name" });

            migrationBuilder.CreateIndex(
                name: "ix_weekly_review_findings_weekly_review_id_severity",
                table: "weekly_review_findings",
                columns: new[] { "weekly_review_id", "severity" });

            migrationBuilder.CreateIndex(
                name: "ix_weekly_review_trade_references_trade_id",
                table: "weekly_review_trade_references",
                column: "trade_id");

            migrationBuilder.CreateIndex(
                name: "ix_weekly_reviews_trading_account_id_week_start_date",
                table: "weekly_reviews",
                columns: new[] { "trading_account_id", "week_start_date" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "agent_runs");

            migrationBuilder.DropTable(
                name: "import_batches");

            migrationBuilder.DropTable(
                name: "trade_executions");

            migrationBuilder.DropTable(
                name: "trade_journal_entries");

            migrationBuilder.DropTable(
                name: "trade_screenshots");

            migrationBuilder.DropTable(
                name: "trade_tags");

            migrationBuilder.DropTable(
                name: "weekly_review_trade_references");

            migrationBuilder.DropTable(
                name: "tags");

            migrationBuilder.DropTable(
                name: "trades");

            migrationBuilder.DropTable(
                name: "weekly_review_findings");

            migrationBuilder.DropTable(
                name: "weekly_reviews");

            migrationBuilder.DropTable(
                name: "trading_accounts");
        }
    }
}
