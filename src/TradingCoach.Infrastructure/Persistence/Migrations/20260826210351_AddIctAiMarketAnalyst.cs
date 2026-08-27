using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TradingCoach.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddIctAiMarketAnalyst : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ict_market_ai_analysis_id",
                table: "agent_runs",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ict_market_ai_analyses",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    agent_run_id = table.Column<Guid>(type: "uuid", nullable: false),
                    as_of_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ict_configuration_version = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    market_data_input_hash = table.Column<string>(type: "character(64)", fixedLength: true, maxLength: 64, nullable: false),
                    ict_analysis_input_hash = table.Column<string>(type: "character(64)", fixedLength: true, maxLength: 64, nullable: false),
                    ai_input_hash = table.Column<string>(type: "character(64)", fixedLength: true, maxLength: 64, nullable: false),
                    analysis_key = table.Column<string>(type: "character(64)", fixedLength: true, maxLength: 64, nullable: false),
                    generation = table.Column<int>(type: "integer", nullable: false),
                    provider = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    model = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    prompt_version = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    prompt_hash = table.Column<string>(type: "character(64)", fixedLength: true, maxLength: 64, nullable: false),
                    output_schema_version = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    output_schema_hash = table.Column<string>(type: "character(64)", fixedLength: true, maxLength: 64, nullable: false),
                    status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    output_language = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    input_json = table.Column<string>(type: "jsonb", nullable: false),
                    provider_response_id = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    provider_request_id = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    client_request_id = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    structured_output_json = table.Column<string>(type: "jsonb", nullable: true),
                    validation_summary_json = table.Column<string>(type: "jsonb", nullable: true),
                    nq_decision = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    es_decision = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    ym_decision = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    was_semantic_repair_used = table.Column<bool>(type: "boolean", nullable: false),
                    is_current = table.Column<bool>(type: "boolean", nullable: false),
                    is_stale = table.Column<bool>(type: "boolean", nullable: false),
                    stale_since = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    stale_reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    failed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    superseded_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    error_code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    error_category = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    safe_failure_reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ict_market_ai_analyses", x => x.id);
                    table.CheckConstraint("ck_ict_market_ai_analyses_generation", "generation > 0");
                    table.ForeignKey(
                        name: "fk_ict_market_ai_analyses_agent_runs_agent_run_id",
                        column: x => x.agent_run_id,
                        principalTable: "agent_runs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_ict_market_ai_analyses_identity_users_user_id",
                        column: x => x.user_id,
                        principalTable: "identity_users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ict_market_ai_analysis_ict_runs",
                columns: table => new
                {
                    ict_market_ai_analysis_id = table.Column<Guid>(type: "uuid", nullable: false),
                    ict_analysis_run_id = table.Column<Guid>(type: "uuid", nullable: false),
                    root_symbol = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    market_data_input_hash = table.Column<string>(type: "character(64)", fixedLength: true, maxLength: 64, nullable: false),
                    ict_analysis_input_hash = table.Column<string>(type: "character(64)", fixedLength: true, maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ict_market_ai_analysis_ict_runs", x => new { x.ict_market_ai_analysis_id, x.ict_analysis_run_id });
                    table.ForeignKey(
                        name: "fk_ict_market_ai_analysis_ict_runs_ict_analysis_runs_ict_analy",
                        column: x => x.ict_analysis_run_id,
                        principalTable: "ict_analysis_runs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_ict_market_ai_analysis_ict_runs_ict_market_ai_analyses_ict_",
                        column: x => x.ict_market_ai_analysis_id,
                        principalTable: "ict_market_ai_analyses",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_agent_runs_ict_market_ai_analysis_id",
                table: "agent_runs",
                column: "ict_market_ai_analysis_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_ict_market_ai_analyses_agent_run_id",
                table: "ict_market_ai_analyses",
                column: "agent_run_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_ict_market_ai_analyses_ai_input_hash",
                table: "ict_market_ai_analyses",
                column: "ai_input_hash");

            migrationBuilder.CreateIndex(
                name: "ix_ict_market_ai_analyses_analysis_key",
                table: "ict_market_ai_analyses",
                column: "analysis_key");

            migrationBuilder.CreateIndex(
                name: "ix_ict_market_ai_analyses_analysis_key_generation",
                table: "ict_market_ai_analyses",
                columns: new[] { "analysis_key", "generation" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_ict_market_ai_analyses_is_current_as_of_utc",
                table: "ict_market_ai_analyses",
                columns: new[] { "is_current", "as_of_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_ict_market_ai_analyses_status_created_at",
                table: "ict_market_ai_analyses",
                columns: new[] { "status", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_ict_market_ai_analyses_user_id_as_of_utc",
                table: "ict_market_ai_analyses",
                columns: new[] { "user_id", "as_of_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_ict_market_ai_analysis_ict_runs_ict_analysis_run_id",
                table: "ict_market_ai_analysis_ict_runs",
                column: "ict_analysis_run_id");

            migrationBuilder.CreateIndex(
                name: "ix_ict_market_ai_analysis_ict_runs_ict_market_ai_analysis_id_r",
                table: "ict_market_ai_analysis_ict_runs",
                columns: new[] { "ict_market_ai_analysis_id", "root_symbol" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ict_market_ai_analysis_ict_runs");

            migrationBuilder.DropTable(
                name: "ict_market_ai_analyses");

            migrationBuilder.DropIndex(
                name: "ix_agent_runs_ict_market_ai_analysis_id",
                table: "agent_runs");

            migrationBuilder.DropColumn(
                name: "ict_market_ai_analysis_id",
                table: "agent_runs");
        }
    }
}
