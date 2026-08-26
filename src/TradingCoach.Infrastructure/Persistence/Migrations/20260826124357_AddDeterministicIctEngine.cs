using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TradingCoach.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddDeterministicIctEngine : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ict_analysis_runs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    root_symbol = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    futures_contract_id = table.Column<Guid>(type: "uuid", nullable: true),
                    from_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    to_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    base_timeframe = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    configuration_version = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    market_data_input_hash = table.Column<string>(type: "character(64)", fixedLength: true, maxLength: 64, nullable: false),
                    analysis_input_hash = table.Column<string>(type: "character(64)", fixedLength: true, maxLength: 64, nullable: false),
                    feature_count = table.Column<int>(type: "integer", nullable: false),
                    warning_count = table.Column<int>(type: "integer", nullable: false),
                    processed_bar_count = table.Column<int>(type: "integer", nullable: false),
                    total_bar_count = table.Column<int>(type: "integer", nullable: false),
                    attempt_count = table.Column<int>(type: "integer", nullable: false),
                    max_attempts = table.Column<int>(type: "integer", nullable: false),
                    lease_owner = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    lease_expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    next_attempt_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    failed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    error_code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    safe_failure_reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    is_stale = table.Column<bool>(type: "boolean", nullable: false),
                    stale_since = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    stale_reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    requested_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ict_analysis_runs", x => x.id);
                    table.CheckConstraint("ck_ict_analysis_runs_attempts", "attempt_count >= 0 AND max_attempts > 0 AND attempt_count <= max_attempts");
                    table.CheckConstraint("ck_ict_analysis_runs_counts", "feature_count >= 0 AND warning_count >= 0 AND processed_bar_count >= 0 AND total_bar_count >= 0");
                    table.CheckConstraint("ck_ict_analysis_runs_period", "to_utc > from_utc");
                    table.ForeignKey(
                        name: "fk_ict_analysis_runs_futures_contracts_futures_contract_id",
                        column: x => x.futures_contract_id,
                        principalTable: "futures_contracts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ict_analysis_warnings",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    ict_analysis_run_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    message = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    from_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    to_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ict_analysis_warnings", x => x.id);
                    table.ForeignKey(
                        name: "fk_ict_analysis_warnings_ict_analysis_runs_ict_analysis_run_id",
                        column: x => x.ict_analysis_run_id,
                        principalTable: "ict_analysis_runs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ict_features",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    ict_analysis_run_id = table.Column<Guid>(type: "uuid", nullable: false),
                    root_symbol = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    contract_symbol = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    feature_type = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    timeframe = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    direction = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    detected_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    confirmed_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    invalidated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    price = table.Column<decimal>(type: "numeric(20,9)", precision: 20, scale: 9, nullable: true),
                    price_low = table.Column<decimal>(type: "numeric(20,9)", precision: 20, scale: 9, nullable: true),
                    price_high = table.Column<decimal>(type: "numeric(20,9)", precision: 20, scale: 9, nullable: true),
                    state = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    strength = table.Column<decimal>(type: "numeric(20,9)", precision: 20, scale: 9, nullable: true),
                    algorithm_code = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    algorithm_version = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    evidence_json = table.Column<string>(type: "jsonb", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ict_features", x => x.id);
                    table.CheckConstraint("ck_ict_features_price_bounds", "price_low IS NULL OR price_high IS NULL OR price_low <= price_high");
                    table.ForeignKey(
                        name: "fk_ict_features_ict_analysis_runs_ict_analysis_run_id",
                        column: x => x.ict_analysis_run_id,
                        principalTable: "ict_analysis_runs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ict_scenarios",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    ict_analysis_run_id = table.Column<Guid>(type: "uuid", nullable: false),
                    root_symbol = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    evaluated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    type = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    direction = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    score = table.Column<int>(type: "integer", nullable: false),
                    entry_zone_low = table.Column<decimal>(type: "numeric(20,9)", precision: 20, scale: 9, nullable: true),
                    entry_zone_high = table.Column<decimal>(type: "numeric(20,9)", precision: 20, scale: 9, nullable: true),
                    invalidation_price = table.Column<decimal>(type: "numeric(20,9)", precision: 20, scale: 9, nullable: true),
                    state = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    rule_set_version = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    model_code = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    invalidation_rule_code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    invalidation_feature_id = table.Column<Guid>(type: "uuid", nullable: true),
                    session_code = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    htf_aligned = table.Column<bool>(type: "boolean", nullable: false),
                    smt_present = table.Column<bool>(type: "boolean", nullable: false),
                    fvg_present = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ict_scenarios", x => x.id);
                    table.CheckConstraint("ck_ict_scenarios_entry_zone", "entry_zone_low IS NULL OR entry_zone_high IS NULL OR entry_zone_low <= entry_zone_high");
                    table.ForeignKey(
                        name: "fk_ict_scenarios_ict_analysis_runs_ict_analysis_run_id",
                        column: x => x.ict_analysis_run_id,
                        principalTable: "ict_analysis_runs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ict_session_ranges",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    ict_analysis_run_id = table.Column<Guid>(type: "uuid", nullable: false),
                    root_symbol = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    session_code = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    trading_date = table.Column<DateOnly>(type: "date", nullable: false),
                    start_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    end_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    open = table.Column<decimal>(type: "numeric(20,9)", precision: 20, scale: 9, nullable: false),
                    high = table.Column<decimal>(type: "numeric(20,9)", precision: 20, scale: 9, nullable: false),
                    low = table.Column<decimal>(type: "numeric(20,9)", precision: 20, scale: 9, nullable: false),
                    close = table.Column<decimal>(type: "numeric(20,9)", precision: 20, scale: 9, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ict_session_ranges", x => x.id);
                    table.CheckConstraint("ck_ict_session_ranges_values", "end_utc > start_utc AND low <= high");
                    table.ForeignKey(
                        name: "fk_ict_session_ranges_ict_analysis_runs_ict_analysis_run_id",
                        column: x => x.ict_analysis_run_id,
                        principalTable: "ict_analysis_runs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ict_feature_bar_references",
                columns: table => new
                {
                    ict_feature_id = table.Column<Guid>(type: "uuid", nullable: false),
                    market_bar_id = table.Column<Guid>(type: "uuid", nullable: false),
                    role = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ict_feature_bar_references", x => new { x.ict_feature_id, x.market_bar_id, x.role });
                    table.ForeignKey(
                        name: "fk_ict_feature_bar_references_ict_features_ict_feature_id",
                        column: x => x.ict_feature_id,
                        principalTable: "ict_features",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_ict_feature_bar_references_market_bars_market_bar_id",
                        column: x => x.market_bar_id,
                        principalTable: "market_bars",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ict_feature_source_references",
                columns: table => new
                {
                    ict_feature_id = table.Column<Guid>(type: "uuid", nullable: false),
                    source_feature_id = table.Column<Guid>(type: "uuid", nullable: false),
                    role = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ict_feature_source_references", x => new { x.ict_feature_id, x.source_feature_id, x.role });
                    table.ForeignKey(
                        name: "fk_ict_feature_source_references_ict_features_ict_feature_id",
                        column: x => x.ict_feature_id,
                        principalTable: "ict_features",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_ict_feature_source_references_ict_features_source_feature_id",
                        column: x => x.source_feature_id,
                        principalTable: "ict_features",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ict_liquidity_pools",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    ict_analysis_run_id = table.Column<Guid>(type: "uuid", nullable: false),
                    source_feature_id = table.Column<Guid>(type: "uuid", nullable: false),
                    root_symbol = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    type = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    expected_sweep_direction = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    price = table.Column<decimal>(type: "numeric(20,9)", precision: 20, scale: 9, nullable: false),
                    formed_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    swept_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    touch_count = table.Column<int>(type: "integer", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    is_swept = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ict_liquidity_pools", x => x.id);
                    table.CheckConstraint("ck_ict_liquidity_pools_touch_count", "touch_count > 0");
                    table.ForeignKey(
                        name: "fk_ict_liquidity_pools_ict_analysis_runs_ict_analysis_run_id",
                        column: x => x.ict_analysis_run_id,
                        principalTable: "ict_analysis_runs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_ict_liquidity_pools_ict_features_source_feature_id",
                        column: x => x.source_feature_id,
                        principalTable: "ict_features",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ict_scenario_factors",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    ict_scenario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    rule_code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    weight = table.Column<int>(type: "integer", nullable: false),
                    satisfied = table.Column<bool>(type: "boolean", nullable: false),
                    evidence_json = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ict_scenario_factors", x => x.id);
                    table.ForeignKey(
                        name: "fk_ict_scenario_factors_ict_scenarios_ict_scenario_id",
                        column: x => x.ict_scenario_id,
                        principalTable: "ict_scenarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ict_scenario_feature_references",
                columns: table => new
                {
                    ict_scenario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    ict_feature_id = table.Column<Guid>(type: "uuid", nullable: false),
                    role = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ict_scenario_feature_references", x => new { x.ict_scenario_id, x.ict_feature_id, x.role });
                    table.ForeignKey(
                        name: "fk_ict_scenario_feature_references_ict_features_ict_feature_id",
                        column: x => x.ict_feature_id,
                        principalTable: "ict_features",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_ict_scenario_feature_references_ict_scenarios_ict_scenario_",
                        column: x => x.ict_scenario_id,
                        principalTable: "ict_scenarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ict_scenario_objectives",
                columns: table => new
                {
                    ict_scenario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sequence = table.Column<int>(type: "integer", nullable: false),
                    price = table.Column<decimal>(type: "numeric(20,9)", precision: 20, scale: 9, nullable: false),
                    source_feature_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ict_scenario_objectives", x => new { x.ict_scenario_id, x.sequence });
                    table.ForeignKey(
                        name: "fk_ict_scenario_objectives_ict_features_source_feature_id",
                        column: x => x.source_feature_id,
                        principalTable: "ict_features",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_ict_scenario_objectives_ict_scenarios_ict_scenario_id",
                        column: x => x.ict_scenario_id,
                        principalTable: "ict_scenarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ict_scenario_outcomes",
                columns: table => new
                {
                    ict_scenario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    triggered_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    first_target_hit_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    invalidation_hit_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    maximum_favorable_excursion = table.Column<decimal>(type: "numeric(20,9)", precision: 20, scale: 9, nullable: true),
                    maximum_adverse_excursion = table.Column<decimal>(type: "numeric(20,9)", precision: 20, scale: 9, nullable: true),
                    status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ict_scenario_outcomes", x => x.ict_scenario_id);
                    table.ForeignKey(
                        name: "fk_ict_scenario_outcomes_ict_scenarios_ict_scenario_id",
                        column: x => x.ict_scenario_id,
                        principalTable: "ict_scenarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_ict_analysis_runs_analysis_input_hash",
                table: "ict_analysis_runs",
                column: "analysis_input_hash");

            migrationBuilder.CreateIndex(
                name: "ix_ict_analysis_runs_futures_contract_id",
                table: "ict_analysis_runs",
                column: "futures_contract_id");

            migrationBuilder.CreateIndex(
                name: "ix_ict_analysis_runs_lease_expires_at",
                table: "ict_analysis_runs",
                column: "lease_expires_at");

            migrationBuilder.CreateIndex(
                name: "ix_ict_analysis_runs_root_symbol_from_utc_to_utc",
                table: "ict_analysis_runs",
                columns: new[] { "root_symbol", "from_utc", "to_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_ict_analysis_runs_status_created_at",
                table: "ict_analysis_runs",
                columns: new[] { "status", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_ict_analysis_warnings_ict_analysis_run_id_code",
                table: "ict_analysis_warnings",
                columns: new[] { "ict_analysis_run_id", "code" });

            migrationBuilder.CreateIndex(
                name: "ix_ict_feature_bar_references_market_bar_id",
                table: "ict_feature_bar_references",
                column: "market_bar_id");

            migrationBuilder.CreateIndex(
                name: "ix_ict_feature_source_references_source_feature_id",
                table: "ict_feature_source_references",
                column: "source_feature_id");

            migrationBuilder.CreateIndex(
                name: "ix_ict_features_ict_analysis_run_id_feature_type_detected_at_u",
                table: "ict_features",
                columns: new[] { "ict_analysis_run_id", "feature_type", "detected_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_ict_features_root_symbol_feature_type_detected_at_utc",
                table: "ict_features",
                columns: new[] { "root_symbol", "feature_type", "detected_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_ict_features_state_feature_type",
                table: "ict_features",
                columns: new[] { "state", "feature_type" });

            migrationBuilder.CreateIndex(
                name: "ix_ict_liquidity_pools_ict_analysis_run_id_type_formed_at_utc",
                table: "ict_liquidity_pools",
                columns: new[] { "ict_analysis_run_id", "type", "formed_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_ict_liquidity_pools_root_symbol_is_active_price",
                table: "ict_liquidity_pools",
                columns: new[] { "root_symbol", "is_active", "price" });

            migrationBuilder.CreateIndex(
                name: "ix_ict_liquidity_pools_source_feature_id",
                table: "ict_liquidity_pools",
                column: "source_feature_id");

            migrationBuilder.CreateIndex(
                name: "ix_ict_scenario_factors_ict_scenario_id_rule_code",
                table: "ict_scenario_factors",
                columns: new[] { "ict_scenario_id", "rule_code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_ict_scenario_feature_references_ict_feature_id",
                table: "ict_scenario_feature_references",
                column: "ict_feature_id");

            migrationBuilder.CreateIndex(
                name: "ix_ict_scenario_objectives_source_feature_id",
                table: "ict_scenario_objectives",
                column: "source_feature_id");

            migrationBuilder.CreateIndex(
                name: "ix_ict_scenario_outcomes_status",
                table: "ict_scenario_outcomes",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "ix_ict_scenarios_ict_analysis_run_id_score",
                table: "ict_scenarios",
                columns: new[] { "ict_analysis_run_id", "score" });

            migrationBuilder.CreateIndex(
                name: "ix_ict_scenarios_ict_analysis_run_id_state",
                table: "ict_scenarios",
                columns: new[] { "ict_analysis_run_id", "state" });

            migrationBuilder.CreateIndex(
                name: "ix_ict_scenarios_model_code_direction_score",
                table: "ict_scenarios",
                columns: new[] { "model_code", "direction", "score" });

            migrationBuilder.CreateIndex(
                name: "ix_ict_scenarios_root_symbol_evaluated_at_utc",
                table: "ict_scenarios",
                columns: new[] { "root_symbol", "evaluated_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_ict_scenarios_session_code_htf_aligned_smt_present_fvg_pres",
                table: "ict_scenarios",
                columns: new[] { "session_code", "htf_aligned", "smt_present", "fvg_present" });

            migrationBuilder.CreateIndex(
                name: "ix_ict_session_ranges_ict_analysis_run_id_root_symbol_session_",
                table: "ict_session_ranges",
                columns: new[] { "ict_analysis_run_id", "root_symbol", "session_code", "trading_date" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ict_analysis_warnings");

            migrationBuilder.DropTable(
                name: "ict_feature_bar_references");

            migrationBuilder.DropTable(
                name: "ict_feature_source_references");

            migrationBuilder.DropTable(
                name: "ict_liquidity_pools");

            migrationBuilder.DropTable(
                name: "ict_scenario_factors");

            migrationBuilder.DropTable(
                name: "ict_scenario_feature_references");

            migrationBuilder.DropTable(
                name: "ict_scenario_objectives");

            migrationBuilder.DropTable(
                name: "ict_scenario_outcomes");

            migrationBuilder.DropTable(
                name: "ict_session_ranges");

            migrationBuilder.DropTable(
                name: "ict_features");

            migrationBuilder.DropTable(
                name: "ict_scenarios");

            migrationBuilder.DropTable(
                name: "ict_analysis_runs");
        }
    }
}
