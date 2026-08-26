using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace TradingCoach.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddMarketDataFoundation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "futures_products",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    root_symbol = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    exchange = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    currency = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    tick_size = table.Column<decimal>(type: "numeric(18,9)", precision: 18, scale: 9, nullable: false),
                    tick_value = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false),
                    point_value = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_futures_products", x => x.id);
                    table.CheckConstraint("ck_futures_products_point_value", "point_value > 0");
                    table.CheckConstraint("ck_futures_products_tick_size", "tick_size > 0");
                    table.CheckConstraint("ck_futures_products_tick_value", "tick_value > 0");
                });

            migrationBuilder.CreateTable(
                name: "market_calendar_overrides",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    product = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    date = table.Column<DateOnly>(type: "date", nullable: false),
                    type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    open_local = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                    close_local = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                    time_zone_id = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    source = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_market_calendar_overrides", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "market_data_jobs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    job_type = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    request_json = table.Column<string>(type: "jsonb", nullable: false),
                    requested_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    ingestion_run_id = table.Column<Guid>(type: "uuid", nullable: true),
                    scheduled_for = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    attempt_count = table.Column<int>(type: "integer", nullable: false),
                    max_attempts = table.Column<int>(type: "integer", nullable: false),
                    processed_count = table.Column<int>(type: "integer", nullable: false),
                    total_count = table.Column<int>(type: "integer", nullable: false),
                    next_attempt_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    lease_owner = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    lease_expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    error_code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    safe_failure_reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_market_data_jobs", x => x.id);
                    table.CheckConstraint("ck_market_data_jobs_attempts", "attempt_count >= 0 AND max_attempts > 0 AND attempt_count <= max_attempts");
                    table.ForeignKey(
                        name: "fk_market_data_jobs_identity_users_requested_by_user_id",
                        column: x => x.requested_by_user_id,
                        principalTable: "identity_users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "futures_contracts",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    futures_product_id = table.Column<Guid>(type: "uuid", nullable: false),
                    symbol = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    provider = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    provider_symbol = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    expiration_month_code = table.Column<string>(type: "character varying(1)", maxLength: 1, nullable: false),
                    expiration_year = table.Column<int>(type: "integer", nullable: false),
                    first_trade_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    last_trade_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    expiration_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    provider_instrument_id = table.Column<long>(type: "bigint", nullable: true),
                    is_outright = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    definition_effective_from = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    definition_effective_to = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_futures_contracts", x => x.id);
                    table.ForeignKey(
                        name: "fk_futures_contracts_futures_products_futures_product_id",
                        column: x => x.futures_product_id,
                        principalTable: "futures_products",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "futures_contract_provider_identities",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    futures_contract_id = table.Column<Guid>(type: "uuid", nullable: false),
                    provider = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    provider_symbol = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    provider_instrument_id = table.Column<long>(type: "bigint", nullable: true),
                    effective_from = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    effective_to = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_futures_contract_provider_identities", x => x.id);
                    table.ForeignKey(
                        name: "fk_futures_contract_provider_identities_futures_contracts_futu",
                        column: x => x.futures_contract_id,
                        principalTable: "futures_contracts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "futures_contract_rolls",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    futures_product_id = table.Column<Guid>(type: "uuid", nullable: false),
                    from_contract_id = table.Column<Guid>(type: "uuid", nullable: false),
                    to_contract_id = table.Column<Guid>(type: "uuid", nullable: false),
                    roll_rule = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    effective_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    source = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_futures_contract_rolls", x => x.id);
                    table.ForeignKey(
                        name: "fk_futures_contract_rolls_futures_contracts_from_contract_id",
                        column: x => x.from_contract_id,
                        principalTable: "futures_contracts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_futures_contract_rolls_futures_contracts_to_contract_id",
                        column: x => x.to_contract_id,
                        principalTable: "futures_contracts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_futures_contract_rolls_futures_products_futures_product_id",
                        column: x => x.futures_product_id,
                        principalTable: "futures_products",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "market_data_gaps",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    futures_contract_id = table.Column<Guid>(type: "uuid", nullable: false),
                    timeframe = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    from_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    to_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    expected_missing_bars = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    detected_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    resolved_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_market_data_gaps", x => x.id);
                    table.ForeignKey(
                        name: "fk_market_data_gaps_futures_contracts_futures_contract_id",
                        column: x => x.futures_contract_id,
                        principalTable: "futures_contracts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "market_data_ingestion_runs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    provider = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    type = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    root_symbol = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    futures_contract_id = table.Column<Guid>(type: "uuid", nullable: true),
                    timeframe = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    requested_from = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    requested_to = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    effective_from = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    effective_to = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    provider_record_count = table.Column<int>(type: "integer", nullable: false),
                    inserted_count = table.Column<int>(type: "integer", nullable: false),
                    updated_count = table.Column<int>(type: "integer", nullable: false),
                    duplicate_count = table.Column<int>(type: "integer", nullable: false),
                    rejected_count = table.Column<int>(type: "integer", nullable: false),
                    gap_count = table.Column<int>(type: "integer", nullable: false),
                    provider_request_id = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    error_code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    safe_failure_reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    requested_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_market_data_ingestion_runs", x => x.id);
                    table.ForeignKey(
                        name: "fk_market_data_ingestion_runs_futures_contracts_futures_contra",
                        column: x => x.futures_contract_id,
                        principalTable: "futures_contracts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_market_data_ingestion_runs_identity_users_requested_by_user",
                        column: x => x.requested_by_user_id,
                        principalTable: "identity_users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "market_bars",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    futures_product_id = table.Column<Guid>(type: "uuid", nullable: false),
                    futures_contract_id = table.Column<Guid>(type: "uuid", nullable: false),
                    timeframe = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    open_time_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    close_time_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    open = table.Column<decimal>(type: "numeric(20,9)", precision: 20, scale: 9, nullable: false),
                    high = table.Column<decimal>(type: "numeric(20,9)", precision: 20, scale: 9, nullable: false),
                    low = table.Column<decimal>(type: "numeric(20,9)", precision: 20, scale: 9, nullable: false),
                    close = table.Column<decimal>(type: "numeric(20,9)", precision: 20, scale: 9, nullable: false),
                    volume = table.Column<decimal>(type: "numeric(24,6)", precision: 24, scale: 6, nullable: false),
                    provider = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    provider_dataset = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    provider_instrument_id = table.Column<long>(type: "bigint", nullable: true),
                    quality_status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    source_ingestion_run_id = table.Column<Guid>(type: "uuid", nullable: false),
                    provider_updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_market_bars", x => x.id);
                    table.CheckConstraint("ck_market_bars_time", "close_time_utc > open_time_utc");
                    table.CheckConstraint("ck_market_bars_volume", "volume >= 0");
                    table.ForeignKey(
                        name: "fk_market_bars_futures_contracts_futures_contract_id",
                        column: x => x.futures_contract_id,
                        principalTable: "futures_contracts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_market_bars_futures_products_futures_product_id",
                        column: x => x.futures_product_id,
                        principalTable: "futures_products",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_market_bars_market_data_ingestion_runs_source_ingestion_run",
                        column: x => x.source_ingestion_run_id,
                        principalTable: "market_data_ingestion_runs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "market_bar_revisions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    market_bar_id = table.Column<Guid>(type: "uuid", nullable: false),
                    ingestion_run_id = table.Column<Guid>(type: "uuid", nullable: false),
                    previous_open = table.Column<decimal>(type: "numeric(20,9)", precision: 20, scale: 9, nullable: false),
                    previous_high = table.Column<decimal>(type: "numeric(20,9)", precision: 20, scale: 9, nullable: false),
                    previous_low = table.Column<decimal>(type: "numeric(20,9)", precision: 20, scale: 9, nullable: false),
                    previous_close = table.Column<decimal>(type: "numeric(20,9)", precision: 20, scale: 9, nullable: false),
                    previous_volume = table.Column<decimal>(type: "numeric(24,6)", precision: 24, scale: 6, nullable: false),
                    previous_quality_status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_market_bar_revisions", x => x.id);
                    table.ForeignKey(
                        name: "fk_market_bar_revisions_market_bars_market_bar_id",
                        column: x => x.market_bar_id,
                        principalTable: "market_bars",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_market_bar_revisions_market_data_ingestion_runs_ingestion_r",
                        column: x => x.ingestion_run_id,
                        principalTable: "market_data_ingestion_runs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "futures_products",
                columns: new[] { "id", "created_at", "currency", "exchange", "is_active", "name", "point_value", "root_symbol", "tick_size", "tick_value", "updated_at" },
                values: new object[,]
                {
                    { new Guid("7f4f26e9-7041-4b74-8ea3-5e55a72b9a01"), new DateTimeOffset(new DateTime(2026, 8, 20, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "USD", "CME", true, "E-mini Nasdaq-100 Futures", 20m, "NQ", 0.25m, 5m, new DateTimeOffset(new DateTime(2026, 8, 20, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("7f4f26e9-7041-4b74-8ea3-5e55a72b9a02"), new DateTimeOffset(new DateTime(2026, 8, 20, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "USD", "CME", true, "E-mini S&P 500 Futures", 50m, "ES", 0.25m, 12.50m, new DateTimeOffset(new DateTime(2026, 8, 20, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("7f4f26e9-7041-4b74-8ea3-5e55a72b9a03"), new DateTimeOffset(new DateTime(2026, 8, 20, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "USD", "CBOT/CME Group", true, "E-mini Dow Futures", 5m, "YM", 1m, 5m, new DateTimeOffset(new DateTime(2026, 8, 20, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) }
                });

            migrationBuilder.CreateIndex(
                name: "ix_futures_contract_provider_identities_futures_contract_id_pr",
                table: "futures_contract_provider_identities",
                columns: new[] { "futures_contract_id", "provider", "effective_from" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_futures_contract_provider_identities_provider_provider_inst",
                table: "futures_contract_provider_identities",
                columns: new[] { "provider", "provider_instrument_id", "effective_from" });

            migrationBuilder.CreateIndex(
                name: "ix_futures_contract_rolls_from_contract_id",
                table: "futures_contract_rolls",
                column: "from_contract_id");

            migrationBuilder.CreateIndex(
                name: "ix_futures_contract_rolls_futures_product_id_roll_rule_effecti",
                table: "futures_contract_rolls",
                columns: new[] { "futures_product_id", "roll_rule", "effective_at" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_futures_contract_rolls_to_contract_id",
                table: "futures_contract_rolls",
                column: "to_contract_id");

            migrationBuilder.CreateIndex(
                name: "ix_futures_contracts_futures_product_id_expiration_at",
                table: "futures_contracts",
                columns: new[] { "futures_product_id", "expiration_at" });

            migrationBuilder.CreateIndex(
                name: "ix_futures_contracts_futures_product_id_symbol",
                table: "futures_contracts",
                columns: new[] { "futures_product_id", "symbol" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_futures_contracts_is_active_expiration_at",
                table: "futures_contracts",
                columns: new[] { "is_active", "expiration_at" });

            migrationBuilder.CreateIndex(
                name: "ix_futures_contracts_provider_provider_instrument_id",
                table: "futures_contracts",
                columns: new[] { "provider", "provider_instrument_id" });

            migrationBuilder.CreateIndex(
                name: "ix_futures_products_is_active",
                table: "futures_products",
                column: "is_active");

            migrationBuilder.CreateIndex(
                name: "ix_futures_products_root_symbol",
                table: "futures_products",
                column: "root_symbol",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_market_bar_revisions_ingestion_run_id",
                table: "market_bar_revisions",
                column: "ingestion_run_id");

            migrationBuilder.CreateIndex(
                name: "ix_market_bar_revisions_market_bar_id_created_at",
                table: "market_bar_revisions",
                columns: new[] { "market_bar_id", "created_at" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_market_bars_futures_contract_id_timeframe_open_time_utc",
                table: "market_bars",
                columns: new[] { "futures_contract_id", "timeframe", "open_time_utc" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_market_bars_futures_product_id_timeframe_open_time_utc",
                table: "market_bars",
                columns: new[] { "futures_product_id", "timeframe", "open_time_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_market_bars_quality_status_open_time_utc",
                table: "market_bars",
                columns: new[] { "quality_status", "open_time_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_market_bars_source_ingestion_run_id",
                table: "market_bars",
                column: "source_ingestion_run_id");

            migrationBuilder.CreateIndex(
                name: "ix_market_calendar_overrides_product_date",
                table: "market_calendar_overrides",
                columns: new[] { "product", "date" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_market_data_gaps_futures_contract_id_timeframe_from_utc_to_",
                table: "market_data_gaps",
                columns: new[] { "futures_contract_id", "timeframe", "from_utc", "to_utc" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_market_data_gaps_status_futures_contract_id",
                table: "market_data_gaps",
                columns: new[] { "status", "futures_contract_id" });

            migrationBuilder.CreateIndex(
                name: "ix_market_data_ingestion_runs_futures_contract_id",
                table: "market_data_ingestion_runs",
                column: "futures_contract_id");

            migrationBuilder.CreateIndex(
                name: "ix_market_data_ingestion_runs_requested_by_user_id",
                table: "market_data_ingestion_runs",
                column: "requested_by_user_id");

            migrationBuilder.CreateIndex(
                name: "ix_market_data_ingestion_runs_root_symbol_started_at",
                table: "market_data_ingestion_runs",
                columns: new[] { "root_symbol", "started_at" });

            migrationBuilder.CreateIndex(
                name: "ix_market_data_ingestion_runs_status_created_at",
                table: "market_data_ingestion_runs",
                columns: new[] { "status", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_market_data_jobs_lease_expires_at",
                table: "market_data_jobs",
                column: "lease_expires_at");

            migrationBuilder.CreateIndex(
                name: "ix_market_data_jobs_requested_by_user_id_created_at",
                table: "market_data_jobs",
                columns: new[] { "requested_by_user_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_market_data_jobs_status_scheduled_for",
                table: "market_data_jobs",
                columns: new[] { "status", "scheduled_for" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "futures_contract_provider_identities");

            migrationBuilder.DropTable(
                name: "futures_contract_rolls");

            migrationBuilder.DropTable(
                name: "market_bar_revisions");

            migrationBuilder.DropTable(
                name: "market_calendar_overrides");

            migrationBuilder.DropTable(
                name: "market_data_gaps");

            migrationBuilder.DropTable(
                name: "market_data_jobs");

            migrationBuilder.DropTable(
                name: "market_bars");

            migrationBuilder.DropTable(
                name: "market_data_ingestion_runs");

            migrationBuilder.DropTable(
                name: "futures_contracts");

            migrationBuilder.DropTable(
                name: "futures_products");
        }
    }
}
