using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TradingCoach.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddWeeklyStatisticsEngine : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_weekly_reviews_trading_account_id_week_start_date",
                table: "weekly_reviews");

            migrationBuilder.AlterColumn<decimal>(
                name: "win_rate",
                table: "weekly_reviews",
                type: "numeric(12,6)",
                precision: 12,
                scale: 6,
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "numeric(10,4)",
                oldPrecision: 10,
                oldScale: 4,
                oldNullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "profit_factor",
                table: "weekly_reviews",
                type: "numeric(12,6)",
                precision: 12,
                scale: 6,
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "numeric(10,4)",
                oldPrecision: 10,
                oldScale: 4,
                oldNullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "average_r_multiple",
                table: "weekly_reviews",
                type: "numeric(12,6)",
                precision: 12,
                scale: 6,
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "numeric(10,4)",
                oldPrecision: 10,
                oldScale: 4,
                oldNullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "average_loser",
                table: "weekly_reviews",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "average_trade_duration_minutes",
                table: "weekly_reviews",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "average_winner",
                table: "weekly_reviews",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "best_r_multiple",
                table: "weekly_reviews",
                type: "numeric(12,6)",
                precision: 12,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "breakeven_rate",
                table: "weekly_reviews",
                type: "numeric(12,6)",
                precision: 12,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "breakeven_trade_count",
                table: "weekly_reviews",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "calculation_version",
                table: "weekly_reviews",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "failure_reason",
                table: "weekly_reviews",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "gross_loss",
                table: "weekly_reviews",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "gross_profit",
                table: "weekly_reviews",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "input_hash",
                table: "weekly_reviews",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<decimal>(
                name: "largest_loser",
                table: "weekly_reviews",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "largest_winner",
                table: "weekly_reviews",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "losing_trade_count",
                table: "weekly_reviews",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "loss_rate",
                table: "weekly_reviews",
                type: "numeric(12,6)",
                precision: 12,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "maximum_drawdown_percent",
                table: "weekly_reviews",
                type: "numeric(12,6)",
                precision: 12,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "maximum_losing_streak",
                table: "weekly_reviews",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "maximum_winning_streak",
                table: "weekly_reviews",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "median_r_multiple",
                table: "weekly_reviews",
                type: "numeric(12,6)",
                precision: 12,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "median_trade_duration_minutes",
                table: "weekly_reviews",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "payoff_ratio",
                table: "weekly_reviews",
                type: "numeric(12,6)",
                precision: 12,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "period_end_utc",
                table: "weekly_reviews",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "period_start_utc",
                table: "weekly_reviews",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

            migrationBuilder.AddColumn<decimal>(
                name: "plan_adherence_rate",
                table: "weekly_reviews",
                type: "numeric(12,6)",
                precision: 12,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "statistics_completed_at",
                table: "weekly_reviews",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "time_zone_id",
                table: "weekly_reviews",
                type: "character varying(128)",
                maxLength: 128,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "warnings_json",
                table: "weekly_reviews",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "winning_trade_count",
                table: "weekly_reviews",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "worst_r_multiple",
                table: "weekly_reviews",
                type: "numeric(12,6)",
                precision: 12,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "source",
                table: "weekly_review_findings",
                type: "character varying(24)",
                maxLength: 24,
                nullable: false,
                defaultValue: "Manual");

            // Preserve milestone-one review rows while establishing deterministic UTC
            // period boundaries and traceable legacy calculation metadata.
            migrationBuilder.Sql(
                """
                UPDATE weekly_reviews
                SET time_zone_id = 'UTC',
                    period_start_utc = week_start_date::timestamp AT TIME ZONE 'UTC',
                    period_end_utc = (week_end_date + 1)::timestamp AT TIME ZONE 'UTC',
                    calculation_version = 'legacy',
                    input_hash = 'legacy-' || id::text;

                UPDATE weekly_review_findings
                SET source = 'Manual';
                """);

            migrationBuilder.CreateTable(
                name: "weekly_review_breakdowns",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    weekly_review_id = table.Column<Guid>(type: "uuid", nullable: false),
                    dimension = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    key = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    display_name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    trade_count = table.Column<int>(type: "integer", nullable: false),
                    winning_trade_count = table.Column<int>(type: "integer", nullable: false),
                    losing_trade_count = table.Column<int>(type: "integer", nullable: false),
                    breakeven_trade_count = table.Column<int>(type: "integer", nullable: false),
                    net_profit_loss = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    gross_profit = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    gross_loss = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    win_rate = table.Column<decimal>(type: "numeric(12,6)", precision: 12, scale: 6, nullable: true),
                    profit_factor = table.Column<decimal>(type: "numeric(12,6)", precision: 12, scale: 6, nullable: true),
                    expectancy = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    average_net_profit_loss = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    average_r_multiple = table.Column<decimal>(type: "numeric(12,6)", precision: 12, scale: 6, nullable: true),
                    plan_adherence_rate = table.Column<decimal>(type: "numeric(12,6)", precision: 12, scale: 6, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_weekly_review_breakdowns", x => x.id);
                    table.ForeignKey(
                        name: "fk_weekly_review_breakdowns_weekly_reviews_weekly_review_id",
                        column: x => x.weekly_review_id,
                        principalTable: "weekly_reviews",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "weekly_review_trade_snapshots",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    weekly_review_id = table.Column<Guid>(type: "uuid", nullable: false),
                    trade_id = table.Column<Guid>(type: "uuid", nullable: false),
                    trading_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    instrument = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    contract_symbol = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: true),
                    direction = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    session = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    higher_timeframe_bias = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    setup_name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    followed_trading_plan = table.Column<bool>(type: "boolean", nullable: false),
                    opened_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    closed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    entered_quantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    exited_quantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    average_entry_price = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: true),
                    average_exit_price = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: true),
                    gross_profit_loss = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    commission = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    fees = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    net_profit_loss = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    planned_risk_amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    r_multiple = table.Column<decimal>(type: "numeric(12,6)", precision: 12, scale: 6, nullable: true),
                    duration_minutes = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    primary_emotion = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: true),
                    confidence_score = table.Column<int>(type: "integer", nullable: true),
                    discipline_score = table.Column<int>(type: "integer", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_weekly_review_trade_snapshots", x => x.id);
                    table.ForeignKey(
                        name: "fk_weekly_review_trade_snapshots_trades_trade_id",
                        column: x => x.trade_id,
                        principalTable: "trades",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_weekly_review_trade_snapshots_weekly_reviews_weekly_review_",
                        column: x => x.weekly_review_id,
                        principalTable: "weekly_reviews",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "weekly_review_equity_points",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    weekly_review_id = table.Column<Guid>(type: "uuid", nullable: false),
                    weekly_review_trade_snapshot_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sequence = table.Column<int>(type: "integer", nullable: false),
                    timestamp = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    trade_net_profit_loss = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    cumulative_net_profit_loss = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    running_peak = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    drawdown = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    drawdown_percent = table.Column<decimal>(type: "numeric(12,6)", precision: 12, scale: 6, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_weekly_review_equity_points", x => x.id);
                    table.ForeignKey(
                        name: "fk_weekly_review_equity_points_weekly_review_trade_snapshots_w",
                        column: x => x.weekly_review_trade_snapshot_id,
                        principalTable: "weekly_review_trade_snapshots",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_weekly_review_equity_points_weekly_reviews_weekly_review_id",
                        column: x => x.weekly_review_id,
                        principalTable: "weekly_reviews",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_weekly_reviews_status",
                table: "weekly_reviews",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "ix_weekly_reviews_trading_account_id_period_start_utc_period_e",
                table: "weekly_reviews",
                columns: new[] { "trading_account_id", "period_start_utc", "period_end_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_weekly_reviews_trading_account_id_week_start_date_time_zone",
                table: "weekly_reviews",
                columns: new[] { "trading_account_id", "week_start_date", "time_zone_id" },
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_weekly_reviews_period_range",
                table: "weekly_reviews",
                sql: "period_end_utc > period_start_utc");

            migrationBuilder.AddCheckConstraint(
                name: "ck_weekly_reviews_trade_counts",
                table: "weekly_reviews",
                sql: "trade_count >= 0 AND winning_trade_count >= 0 AND losing_trade_count >= 0 AND breakeven_trade_count >= 0");

            migrationBuilder.CreateIndex(
                name: "ix_weekly_review_findings_weekly_review_id_source",
                table: "weekly_review_findings",
                columns: new[] { "weekly_review_id", "source" });

            migrationBuilder.CreateIndex(
                name: "ix_trades_trading_account_id_status_closed_at",
                table: "trades",
                columns: new[] { "trading_account_id", "status", "closed_at" });

            migrationBuilder.CreateIndex(
                name: "ix_weekly_review_breakdowns_weekly_review_id_dimension",
                table: "weekly_review_breakdowns",
                columns: new[] { "weekly_review_id", "dimension" });

            migrationBuilder.CreateIndex(
                name: "ix_weekly_review_breakdowns_weekly_review_id_dimension_key",
                table: "weekly_review_breakdowns",
                columns: new[] { "weekly_review_id", "dimension", "key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_weekly_review_equity_points_weekly_review_id_sequence",
                table: "weekly_review_equity_points",
                columns: new[] { "weekly_review_id", "sequence" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_weekly_review_equity_points_weekly_review_trade_snapshot_id",
                table: "weekly_review_equity_points",
                column: "weekly_review_trade_snapshot_id");

            migrationBuilder.CreateIndex(
                name: "ix_weekly_review_trade_snapshots_trade_id",
                table: "weekly_review_trade_snapshots",
                column: "trade_id");

            migrationBuilder.CreateIndex(
                name: "ix_weekly_review_trade_snapshots_weekly_review_id_closed_at",
                table: "weekly_review_trade_snapshots",
                columns: new[] { "weekly_review_id", "closed_at" });

            migrationBuilder.CreateIndex(
                name: "ix_weekly_review_trade_snapshots_weekly_review_id_instrument",
                table: "weekly_review_trade_snapshots",
                columns: new[] { "weekly_review_id", "instrument" });

            migrationBuilder.CreateIndex(
                name: "ix_weekly_review_trade_snapshots_weekly_review_id_setup_name",
                table: "weekly_review_trade_snapshots",
                columns: new[] { "weekly_review_id", "setup_name" });

            migrationBuilder.CreateIndex(
                name: "ix_weekly_review_trade_snapshots_weekly_review_id_trade_id",
                table: "weekly_review_trade_snapshots",
                columns: new[] { "weekly_review_id", "trade_id" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "weekly_review_breakdowns");

            migrationBuilder.DropTable(
                name: "weekly_review_equity_points");

            migrationBuilder.DropTable(
                name: "weekly_review_trade_snapshots");

            migrationBuilder.DropIndex(
                name: "ix_weekly_reviews_status",
                table: "weekly_reviews");

            migrationBuilder.DropIndex(
                name: "ix_weekly_reviews_trading_account_id_period_start_utc_period_e",
                table: "weekly_reviews");

            migrationBuilder.DropIndex(
                name: "ix_weekly_reviews_trading_account_id_week_start_date_time_zone",
                table: "weekly_reviews");

            migrationBuilder.DropCheckConstraint(
                name: "ck_weekly_reviews_period_range",
                table: "weekly_reviews");

            migrationBuilder.DropCheckConstraint(
                name: "ck_weekly_reviews_trade_counts",
                table: "weekly_reviews");

            migrationBuilder.DropIndex(
                name: "ix_weekly_review_findings_weekly_review_id_source",
                table: "weekly_review_findings");

            migrationBuilder.DropIndex(
                name: "ix_trades_trading_account_id_status_closed_at",
                table: "trades");

            migrationBuilder.DropColumn(
                name: "average_loser",
                table: "weekly_reviews");

            migrationBuilder.DropColumn(
                name: "average_trade_duration_minutes",
                table: "weekly_reviews");

            migrationBuilder.DropColumn(
                name: "average_winner",
                table: "weekly_reviews");

            migrationBuilder.DropColumn(
                name: "best_r_multiple",
                table: "weekly_reviews");

            migrationBuilder.DropColumn(
                name: "breakeven_rate",
                table: "weekly_reviews");

            migrationBuilder.DropColumn(
                name: "breakeven_trade_count",
                table: "weekly_reviews");

            migrationBuilder.DropColumn(
                name: "calculation_version",
                table: "weekly_reviews");

            migrationBuilder.DropColumn(
                name: "failure_reason",
                table: "weekly_reviews");

            migrationBuilder.DropColumn(
                name: "gross_loss",
                table: "weekly_reviews");

            migrationBuilder.DropColumn(
                name: "gross_profit",
                table: "weekly_reviews");

            migrationBuilder.DropColumn(
                name: "input_hash",
                table: "weekly_reviews");

            migrationBuilder.DropColumn(
                name: "largest_loser",
                table: "weekly_reviews");

            migrationBuilder.DropColumn(
                name: "largest_winner",
                table: "weekly_reviews");

            migrationBuilder.DropColumn(
                name: "losing_trade_count",
                table: "weekly_reviews");

            migrationBuilder.DropColumn(
                name: "loss_rate",
                table: "weekly_reviews");

            migrationBuilder.DropColumn(
                name: "maximum_drawdown_percent",
                table: "weekly_reviews");

            migrationBuilder.DropColumn(
                name: "maximum_losing_streak",
                table: "weekly_reviews");

            migrationBuilder.DropColumn(
                name: "maximum_winning_streak",
                table: "weekly_reviews");

            migrationBuilder.DropColumn(
                name: "median_r_multiple",
                table: "weekly_reviews");

            migrationBuilder.DropColumn(
                name: "median_trade_duration_minutes",
                table: "weekly_reviews");

            migrationBuilder.DropColumn(
                name: "payoff_ratio",
                table: "weekly_reviews");

            migrationBuilder.DropColumn(
                name: "period_end_utc",
                table: "weekly_reviews");

            migrationBuilder.DropColumn(
                name: "period_start_utc",
                table: "weekly_reviews");

            migrationBuilder.DropColumn(
                name: "plan_adherence_rate",
                table: "weekly_reviews");

            migrationBuilder.DropColumn(
                name: "statistics_completed_at",
                table: "weekly_reviews");

            migrationBuilder.DropColumn(
                name: "time_zone_id",
                table: "weekly_reviews");

            migrationBuilder.DropColumn(
                name: "warnings_json",
                table: "weekly_reviews");

            migrationBuilder.DropColumn(
                name: "winning_trade_count",
                table: "weekly_reviews");

            migrationBuilder.DropColumn(
                name: "worst_r_multiple",
                table: "weekly_reviews");

            migrationBuilder.DropColumn(
                name: "source",
                table: "weekly_review_findings");

            migrationBuilder.AlterColumn<decimal>(
                name: "win_rate",
                table: "weekly_reviews",
                type: "numeric(10,4)",
                precision: 10,
                scale: 4,
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "numeric(12,6)",
                oldPrecision: 12,
                oldScale: 6,
                oldNullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "profit_factor",
                table: "weekly_reviews",
                type: "numeric(10,4)",
                precision: 10,
                scale: 4,
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "numeric(12,6)",
                oldPrecision: 12,
                oldScale: 6,
                oldNullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "average_r_multiple",
                table: "weekly_reviews",
                type: "numeric(10,4)",
                precision: 10,
                scale: 4,
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "numeric(12,6)",
                oldPrecision: 12,
                oldScale: 6,
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_weekly_reviews_trading_account_id_week_start_date",
                table: "weekly_reviews",
                columns: new[] { "trading_account_id", "week_start_date" },
                unique: true);
        }
    }
}
