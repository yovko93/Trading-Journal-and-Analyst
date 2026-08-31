using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TradingCoach.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddLiveMarketDataPipeline : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "live_market_data_cursors",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    provider = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    dataset = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    schema = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    root_symbol = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    provider_instrument_id = table.Column<long>(type: "bigint", nullable: false),
                    last_ts_event_ns = table.Column<long>(type: "bigint", nullable: false),
                    records_seen_at_last_ts_event = table.Column<int>(type: "integer", nullable: false),
                    last_sequence = table.Column<long>(type: "bigint", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_live_market_data_cursors", x => x.id);
                    table.CheckConstraint("ck_live_market_data_cursors_ordinal", "records_seen_at_last_ts_event >= 0");
                    table.CheckConstraint("ck_live_market_data_cursors_ts", "last_ts_event_ns >= 0");
                });

            migrationBuilder.CreateTable(
                name: "live_market_data_leases",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    lease_name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    owner_instance_id = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    acquired_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    heartbeat_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_live_market_data_leases", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "live_market_data_sessions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    provider = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    dataset = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    provider_session_id = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    state = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    authenticated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    live_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    last_record_received_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    last_heartbeat_received_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    disconnected_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ended_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    reconnect_count = table.Column<int>(type: "integer", nullable: false),
                    recovery_count = table.Column<int>(type: "integer", nullable: false),
                    records_received = table.Column<long>(type: "bigint", nullable: false),
                    records_accepted = table.Column<long>(type: "bigint", nullable: false),
                    records_deduplicated = table.Column<long>(type: "bigint", nullable: false),
                    records_rejected = table.Column<long>(type: "bigint", nullable: false),
                    disconnect_reason = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    error_code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    safe_failure_reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_live_market_data_sessions", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "live_market_data_diagnostic_snapshots",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    session_id = table.Column<Guid>(type: "uuid", nullable: false),
                    root_symbol = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    contract_symbol = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    provider_instrument_id = table.Column<long>(type: "bigint", nullable: true),
                    connection_state = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    freshness_status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    freshness_reason = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    last_provider_event_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    last_provider_receive_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    last_gateway_send_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    last_local_receive_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    last_finalized_bar_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    event_to_local_p50ms = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: true),
                    event_to_local_p95ms = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: true),
                    event_to_local_p99ms = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: true),
                    gateway_to_local_p50ms = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: true),
                    gateway_to_local_p95ms = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: true),
                    gateway_to_local_p99ms = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: true),
                    records_per_second = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false),
                    channel_depth = table.Column<int>(type: "integer", nullable: false),
                    is_smt_ready = table.Column<bool>(type: "boolean", nullable: false),
                    warnings_json = table.Column<string>(type: "jsonb", nullable: false),
                    captured_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_live_market_data_diagnostic_snapshots", x => x.id);
                    table.ForeignKey(
                        name: "fk_live_market_data_diagnostic_snapshots_live_market_data_sess",
                        column: x => x.session_id,
                        principalTable: "live_market_data_sessions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_live_market_data_cursors_provider_dataset_schema_provider_i",
                table: "live_market_data_cursors",
                columns: new[] { "provider", "dataset", "schema", "provider_instrument_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_live_market_data_cursors_root_symbol_updated_at",
                table: "live_market_data_cursors",
                columns: new[] { "root_symbol", "updated_at" });

            migrationBuilder.CreateIndex(
                name: "ix_live_market_data_diagnostic_snapshots_root_symbol_captured_",
                table: "live_market_data_diagnostic_snapshots",
                columns: new[] { "root_symbol", "captured_at" });

            migrationBuilder.CreateIndex(
                name: "ix_live_market_data_diagnostic_snapshots_session_id_captured_at",
                table: "live_market_data_diagnostic_snapshots",
                columns: new[] { "session_id", "captured_at" });

            migrationBuilder.CreateIndex(
                name: "ix_live_market_data_leases_expires_at",
                table: "live_market_data_leases",
                column: "expires_at");

            migrationBuilder.CreateIndex(
                name: "ix_live_market_data_leases_lease_name",
                table: "live_market_data_leases",
                column: "lease_name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_live_market_data_sessions_started_at",
                table: "live_market_data_sessions",
                column: "started_at");

            migrationBuilder.CreateIndex(
                name: "ix_live_market_data_sessions_state_last_record_received_at",
                table: "live_market_data_sessions",
                columns: new[] { "state", "last_record_received_at" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "live_market_data_cursors");

            migrationBuilder.DropTable(
                name: "live_market_data_diagnostic_snapshots");

            migrationBuilder.DropTable(
                name: "live_market_data_leases");

            migrationBuilder.DropTable(
                name: "live_market_data_sessions");
        }
    }
}
