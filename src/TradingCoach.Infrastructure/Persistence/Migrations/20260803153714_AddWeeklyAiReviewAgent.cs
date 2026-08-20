using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TradingCoach.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddWeeklyAiReviewAgent : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "setup_description",
                table: "weekly_review_trade_snapshots",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "setup_description_truncated",
                table: "weekly_review_trade_snapshots",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "weekly_review_ai_analysis_id",
                table: "weekly_review_findings",
                type: "uuid",
                nullable: true);

            migrationBuilder.AlterColumn<DateTimeOffset>(
                name: "started_at",
                table: "agent_runs",
                type: "timestamp with time zone",
                nullable: true,
                oldClrType: typeof(DateTimeOffset),
                oldType: "timestamp with time zone");

            migrationBuilder.AlterColumn<decimal>(
                name: "estimated_cost",
                table: "agent_runs",
                type: "numeric(18,8)",
                precision: 18,
                scale: 8,
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "numeric(18,6)",
                oldPrecision: 18,
                oldScale: 6,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "error_message",
                table: "agent_runs",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(8000)",
                oldMaxLength: 8000,
                oldNullable: true);

            migrationBuilder.AddColumn<string>(
                name: "analysis_key",
                table: "agent_runs",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "attempt_count",
                table: "agent_runs",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "cached_input_tokens",
                table: "agent_runs",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "client_request_id",
                table: "agent_runs",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "cost_currency",
                table: "agent_runs",
                type: "character varying(3)",
                maxLength: 3,
                nullable: false,
                defaultValue: "USD");

            migrationBuilder.AddColumn<string>(
                name: "error_category",
                table: "agent_runs",
                type: "character varying(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "error_code",
                table: "agent_runs",
                type: "character varying(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_transient_failure",
                table: "agent_runs",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "lease_acquired_at",
                table: "agent_runs",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "lease_expires_at",
                table: "agent_runs",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "lease_owner",
                table: "agent_runs",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "max_attempts",
                table: "agent_runs",
                type: "integer",
                nullable: false,
                defaultValue: 3);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "next_attempt_at",
                table: "agent_runs",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "output_schema_version",
                table: "agent_runs",
                type: "character varying(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "pricing_version",
                table: "agent_runs",
                type: "character varying(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "provider",
                table: "agent_runs",
                type: "character varying(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "Legacy");

            migrationBuilder.AddColumn<string>(
                name: "provider_request_id",
                table: "agent_runs",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "provider_response_id",
                table: "agent_runs",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "reasoning_tokens",
                table: "agent_runs",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "updated_at",
                table: "agent_runs",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

            migrationBuilder.AddColumn<Guid>(
                name: "weekly_review_ai_analysis_id",
                table: "agent_runs",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "weekly_review_ai_analyses",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    weekly_review_id = table.Column<Guid>(type: "uuid", nullable: false),
                    agent_run_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    provider = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    model = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    prompt_version = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    prompt_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    output_schema_version = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    output_schema_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    weekly_review_input_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    ai_input_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    analysis_key = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    generation = table.Column<int>(type: "integer", nullable: false),
                    input_json = table.Column<string>(type: "jsonb", nullable: false),
                    output_language = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    provider_response_id = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    provider_request_id = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    client_request_id = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    overall_assessment = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    executive_summary = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    main_theme = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    structured_output_json = table.Column<string>(type: "jsonb", nullable: true),
                    validation_summary_json = table.Column<string>(type: "jsonb", nullable: true),
                    included_trade_notes = table.Column<bool>(type: "boolean", nullable: false),
                    included_journal_excerpts = table.Column<bool>(type: "boolean", nullable: false),
                    included_setup_descriptions = table.Column<bool>(type: "boolean", nullable: false),
                    included_mistake_notes = table.Column<bool>(type: "boolean", nullable: false),
                    was_semantic_repair_used = table.Column<bool>(type: "boolean", nullable: false),
                    is_current = table.Column<bool>(type: "boolean", nullable: false),
                    superseded_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    failed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    safe_failure_reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    error_code = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    error_category = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_weekly_review_ai_analyses", x => x.id);
                    table.CheckConstraint("ck_weekly_review_ai_analyses_generation", "generation > 0");
                    table.ForeignKey(
                        name: "fk_weekly_review_ai_analyses_agent_runs_agent_run_id",
                        column: x => x.agent_run_id,
                        principalTable: "agent_runs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_weekly_review_ai_analyses_weekly_reviews_weekly_review_id",
                        column: x => x.weekly_review_id,
                        principalTable: "weekly_reviews",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_weekly_review_findings_weekly_review_ai_analysis_id",
                table: "weekly_review_findings",
                column: "weekly_review_ai_analysis_id");

            migrationBuilder.CreateIndex(
                name: "ix_agent_runs_agent_type_status",
                table: "agent_runs",
                columns: new[] { "agent_type", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_agent_runs_analysis_key",
                table: "agent_runs",
                column: "analysis_key");

            migrationBuilder.CreateIndex(
                name: "ix_agent_runs_created_at",
                table: "agent_runs",
                column: "created_at");

            migrationBuilder.CreateIndex(
                name: "ix_agent_runs_lease_expires_at",
                table: "agent_runs",
                column: "lease_expires_at");

            migrationBuilder.CreateIndex(
                name: "ix_agent_runs_status_next_attempt_at",
                table: "agent_runs",
                columns: new[] { "status", "next_attempt_at" });

            migrationBuilder.CreateIndex(
                name: "ix_agent_runs_weekly_review_ai_analysis_id",
                table: "agent_runs",
                column: "weekly_review_ai_analysis_id",
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_agent_runs_attempts",
                table: "agent_runs",
                sql: "attempt_count >= 0 AND max_attempts > 0 AND attempt_count <= max_attempts");

            migrationBuilder.AddCheckConstraint(
                name: "ck_agent_runs_tokens",
                table: "agent_runs",
                sql: "(input_tokens IS NULL OR input_tokens >= 0) AND (output_tokens IS NULL OR output_tokens >= 0) AND (cached_input_tokens IS NULL OR cached_input_tokens >= 0) AND (reasoning_tokens IS NULL OR reasoning_tokens >= 0)");

            migrationBuilder.CreateIndex(
                name: "ix_weekly_review_ai_analyses_agent_run_id",
                table: "weekly_review_ai_analyses",
                column: "agent_run_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_weekly_review_ai_analyses_ai_input_hash",
                table: "weekly_review_ai_analyses",
                column: "ai_input_hash");

            migrationBuilder.CreateIndex(
                name: "ix_weekly_review_ai_analyses_analysis_key_generation",
                table: "weekly_review_ai_analyses",
                columns: new[] { "analysis_key", "generation" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_weekly_review_ai_analyses_status_created_at",
                table: "weekly_review_ai_analyses",
                columns: new[] { "status", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_weekly_review_ai_analyses_weekly_review_id_ai_input_hash_ou",
                table: "weekly_review_ai_analyses",
                columns: new[] { "weekly_review_id", "ai_input_hash", "output_language" },
                unique: true,
                filter: "is_current = true");

            migrationBuilder.CreateIndex(
                name: "ix_weekly_review_ai_analyses_weekly_review_id_created_at",
                table: "weekly_review_ai_analyses",
                columns: new[] { "weekly_review_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_weekly_review_ai_analyses_weekly_review_id_is_current",
                table: "weekly_review_ai_analyses",
                columns: new[] { "weekly_review_id", "is_current" });

            migrationBuilder.AddForeignKey(
                name: "fk_weekly_review_findings_weekly_review_ai_analyses_weekly_rev",
                table: "weekly_review_findings",
                column: "weekly_review_ai_analysis_id",
                principalTable: "weekly_review_ai_analyses",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_weekly_review_findings_weekly_review_ai_analyses_weekly_rev",
                table: "weekly_review_findings");

            migrationBuilder.DropTable(
                name: "weekly_review_ai_analyses");

            migrationBuilder.DropIndex(
                name: "ix_weekly_review_findings_weekly_review_ai_analysis_id",
                table: "weekly_review_findings");

            migrationBuilder.DropIndex(
                name: "ix_agent_runs_agent_type_status",
                table: "agent_runs");

            migrationBuilder.DropIndex(
                name: "ix_agent_runs_analysis_key",
                table: "agent_runs");

            migrationBuilder.DropIndex(
                name: "ix_agent_runs_created_at",
                table: "agent_runs");

            migrationBuilder.DropIndex(
                name: "ix_agent_runs_lease_expires_at",
                table: "agent_runs");

            migrationBuilder.DropIndex(
                name: "ix_agent_runs_status_next_attempt_at",
                table: "agent_runs");

            migrationBuilder.DropIndex(
                name: "ix_agent_runs_weekly_review_ai_analysis_id",
                table: "agent_runs");

            migrationBuilder.DropCheckConstraint(
                name: "ck_agent_runs_attempts",
                table: "agent_runs");

            migrationBuilder.DropCheckConstraint(
                name: "ck_agent_runs_tokens",
                table: "agent_runs");

            migrationBuilder.DropColumn(
                name: "setup_description",
                table: "weekly_review_trade_snapshots");

            migrationBuilder.DropColumn(
                name: "setup_description_truncated",
                table: "weekly_review_trade_snapshots");

            migrationBuilder.DropColumn(
                name: "weekly_review_ai_analysis_id",
                table: "weekly_review_findings");

            migrationBuilder.DropColumn(
                name: "analysis_key",
                table: "agent_runs");

            migrationBuilder.DropColumn(
                name: "attempt_count",
                table: "agent_runs");

            migrationBuilder.DropColumn(
                name: "cached_input_tokens",
                table: "agent_runs");

            migrationBuilder.DropColumn(
                name: "client_request_id",
                table: "agent_runs");

            migrationBuilder.DropColumn(
                name: "cost_currency",
                table: "agent_runs");

            migrationBuilder.DropColumn(
                name: "error_category",
                table: "agent_runs");

            migrationBuilder.DropColumn(
                name: "error_code",
                table: "agent_runs");

            migrationBuilder.DropColumn(
                name: "is_transient_failure",
                table: "agent_runs");

            migrationBuilder.DropColumn(
                name: "lease_acquired_at",
                table: "agent_runs");

            migrationBuilder.DropColumn(
                name: "lease_expires_at",
                table: "agent_runs");

            migrationBuilder.DropColumn(
                name: "lease_owner",
                table: "agent_runs");

            migrationBuilder.DropColumn(
                name: "max_attempts",
                table: "agent_runs");

            migrationBuilder.DropColumn(
                name: "next_attempt_at",
                table: "agent_runs");

            migrationBuilder.DropColumn(
                name: "output_schema_version",
                table: "agent_runs");

            migrationBuilder.DropColumn(
                name: "pricing_version",
                table: "agent_runs");

            migrationBuilder.DropColumn(
                name: "provider",
                table: "agent_runs");

            migrationBuilder.DropColumn(
                name: "provider_request_id",
                table: "agent_runs");

            migrationBuilder.DropColumn(
                name: "provider_response_id",
                table: "agent_runs");

            migrationBuilder.DropColumn(
                name: "reasoning_tokens",
                table: "agent_runs");

            migrationBuilder.DropColumn(
                name: "updated_at",
                table: "agent_runs");

            migrationBuilder.DropColumn(
                name: "weekly_review_ai_analysis_id",
                table: "agent_runs");

            migrationBuilder.AlterColumn<DateTimeOffset>(
                name: "started_at",
                table: "agent_runs",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)),
                oldClrType: typeof(DateTimeOffset),
                oldType: "timestamp with time zone",
                oldNullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "estimated_cost",
                table: "agent_runs",
                type: "numeric(18,6)",
                precision: 18,
                scale: 6,
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "numeric(18,8)",
                oldPrecision: 18,
                oldScale: 8,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "error_message",
                table: "agent_runs",
                type: "character varying(8000)",
                maxLength: 8000,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(1000)",
                oldMaxLength: 1000,
                oldNullable: true);
        }
    }
}
