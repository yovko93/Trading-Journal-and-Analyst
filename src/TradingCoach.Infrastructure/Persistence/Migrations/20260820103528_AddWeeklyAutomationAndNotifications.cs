using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TradingCoach.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddWeeklyAutomationAndNotifications : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "scheduled_jobs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    job_type = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    schedule_key = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    scheduled_for = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    failed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    attempt_count = table.Column<int>(type: "integer", nullable: false),
                    max_attempts = table.Column<int>(type: "integer", nullable: false),
                    next_attempt_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    lease_owner = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    lease_acquired_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    lease_expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    error_code = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    safe_failure_reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    payload_json = table.Column<string>(type: "jsonb", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_scheduled_jobs", x => x.id);
                    table.CheckConstraint("ck_scheduled_jobs_attempts", "attempt_count >= 0 AND max_attempts > 0 AND attempt_count <= max_attempts");
                    table.ForeignKey(
                        name: "fk_scheduled_jobs_identity_users_user_id",
                        column: x => x.user_id,
                        principalTable: "identity_users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "weekly_automation_runs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    trading_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    week_start_date = table.Column<DateOnly>(type: "date", nullable: false),
                    week_end_date = table.Column<DateOnly>(type: "date", nullable: false),
                    time_zone_id = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    weekly_review_id = table.Column<Guid>(type: "uuid", nullable: true),
                    weekly_review_ai_analysis_id = table.Column<Guid>(type: "uuid", nullable: true),
                    statistics_requested = table.Column<bool>(type: "boolean", nullable: false),
                    ai_requested = table.Column<bool>(type: "boolean", nullable: false),
                    statistics_completed = table.Column<bool>(type: "boolean", nullable: false),
                    ai_completed = table.Column<bool>(type: "boolean", nullable: false),
                    scheduled_for = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    failed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    error_code = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    safe_failure_reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_weekly_automation_runs", x => x.id);
                    table.ForeignKey(
                        name: "fk_weekly_automation_runs_identity_users_user_id",
                        column: x => x.user_id,
                        principalTable: "identity_users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_weekly_automation_runs_trading_accounts_trading_account_id",
                        column: x => x.trading_account_id,
                        principalTable: "trading_accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_weekly_automation_runs_weekly_review_ai_analyses_weekly_rev",
                        column: x => x.weekly_review_ai_analysis_id,
                        principalTable: "weekly_review_ai_analyses",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_weekly_automation_runs_weekly_reviews_weekly_review_id",
                        column: x => x.weekly_review_id,
                        principalTable: "weekly_reviews",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "weekly_review_automation_settings",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    is_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    time_zone_id = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    run_day = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    run_time_local = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    generate_statistics = table.Column<bool>(type: "boolean", nullable: false),
                    generate_ai_analysis = table.Column<bool>(type: "boolean", nullable: false),
                    ai_output_language = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    include_trade_notes = table.Column<bool>(type: "boolean", nullable: false),
                    include_journal_excerpts = table.Column<bool>(type: "boolean", nullable: false),
                    include_setup_descriptions = table.Column<bool>(type: "boolean", nullable: false),
                    include_mistake_notes = table.Column<bool>(type: "boolean", nullable: false),
                    send_in_app_notification = table.Column<bool>(type: "boolean", nullable: false),
                    send_email_notification = table.Column<bool>(type: "boolean", nullable: false),
                    monthly_ai_budget_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    monthly_ai_budget_usd = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    max_automatic_ai_analyses_per_day = table.Column<int>(type: "integer", nullable: false),
                    last_scheduled_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    last_successful_run_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    last_failed_run_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_weekly_review_automation_settings", x => x.id);
                    table.CheckConstraint("ck_weekly_automation_budget", "monthly_ai_budget_usd IS NULL OR monthly_ai_budget_usd > 0");
                    table.CheckConstraint("ck_weekly_automation_daily_limit", "max_automatic_ai_analyses_per_day BETWEEN 1 AND 20");
                    table.ForeignKey(
                        name: "fk_weekly_review_automation_settings_identity_users_user_id",
                        column: x => x.user_id,
                        principalTable: "identity_users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "user_notifications",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    type = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    severity = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    message = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    action_url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    is_read = table.Column<bool>(type: "boolean", nullable: false),
                    read_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    related_weekly_review_id = table.Column<Guid>(type: "uuid", nullable: true),
                    related_weekly_ai_analysis_id = table.Column<Guid>(type: "uuid", nullable: true),
                    related_automation_run_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_user_notifications", x => x.id);
                    table.ForeignKey(
                        name: "fk_user_notifications_identity_users_user_id",
                        column: x => x.user_id,
                        principalTable: "identity_users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_user_notifications_weekly_automation_runs_related_automatio",
                        column: x => x.related_automation_run_id,
                        principalTable: "weekly_automation_runs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_user_notifications_weekly_review_ai_analyses_related_weekly",
                        column: x => x.related_weekly_ai_analysis_id,
                        principalTable: "weekly_review_ai_analyses",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_user_notifications_weekly_reviews_related_weekly_review_id",
                        column: x => x.related_weekly_review_id,
                        principalTable: "weekly_reviews",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "weekly_review_automation_accounts",
                columns: table => new
                {
                    automation_settings_id = table.Column<Guid>(type: "uuid", nullable: false),
                    trading_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    is_enabled = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_weekly_review_automation_accounts", x => new { x.automation_settings_id, x.trading_account_id });
                    table.ForeignKey(
                        name: "fk_weekly_review_automation_accounts_trading_accounts_trading_",
                        column: x => x.trading_account_id,
                        principalTable: "trading_accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_weekly_review_automation_accounts_weekly_review_automation_",
                        column: x => x.automation_settings_id,
                        principalTable: "weekly_review_automation_settings",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "notification_deliveries",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_notification_id = table.Column<Guid>(type: "uuid", nullable: false),
                    channel = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    attempt_count = table.Column<int>(type: "integer", nullable: false),
                    max_attempts = table.Column<int>(type: "integer", nullable: false),
                    next_attempt_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    provider_message_id = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    error_code = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    safe_failure_reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    sent_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    failed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_notification_deliveries", x => x.id);
                    table.CheckConstraint("ck_notification_deliveries_attempts", "attempt_count >= 0 AND max_attempts > 0 AND attempt_count <= max_attempts");
                    table.ForeignKey(
                        name: "fk_notification_deliveries_user_notifications_user_notificatio",
                        column: x => x.user_notification_id,
                        principalTable: "user_notifications",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_notification_deliveries_status_next_attempt_at",
                table: "notification_deliveries",
                columns: new[] { "status", "next_attempt_at" });

            migrationBuilder.CreateIndex(
                name: "ix_notification_deliveries_user_notification_id_channel",
                table: "notification_deliveries",
                columns: new[] { "user_notification_id", "channel" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_scheduled_jobs_lease_expires_at",
                table: "scheduled_jobs",
                column: "lease_expires_at");

            migrationBuilder.CreateIndex(
                name: "ix_scheduled_jobs_schedule_key",
                table: "scheduled_jobs",
                column: "schedule_key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_scheduled_jobs_status_next_attempt_at",
                table: "scheduled_jobs",
                columns: new[] { "status", "next_attempt_at" });

            migrationBuilder.CreateIndex(
                name: "ix_scheduled_jobs_status_scheduled_for",
                table: "scheduled_jobs",
                columns: new[] { "status", "scheduled_for" });

            migrationBuilder.CreateIndex(
                name: "ix_scheduled_jobs_user_id",
                table: "scheduled_jobs",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ix_user_notifications_related_automation_run_id",
                table: "user_notifications",
                column: "related_automation_run_id");

            migrationBuilder.CreateIndex(
                name: "ix_user_notifications_related_weekly_ai_analysis_id",
                table: "user_notifications",
                column: "related_weekly_ai_analysis_id");

            migrationBuilder.CreateIndex(
                name: "ix_user_notifications_related_weekly_review_id",
                table: "user_notifications",
                column: "related_weekly_review_id");

            migrationBuilder.CreateIndex(
                name: "ix_user_notifications_user_id_created_at",
                table: "user_notifications",
                columns: new[] { "user_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_user_notifications_user_id_is_read_created_at",
                table: "user_notifications",
                columns: new[] { "user_id", "is_read", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_user_notifications_user_id_type_related_automation_run_id",
                table: "user_notifications",
                columns: new[] { "user_id", "type", "related_automation_run_id" },
                unique: true,
                filter: "related_automation_run_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_weekly_automation_runs_status_scheduled_for",
                table: "weekly_automation_runs",
                columns: new[] { "status", "scheduled_for" });

            migrationBuilder.CreateIndex(
                name: "ix_weekly_automation_runs_trading_account_id_week_start_date",
                table: "weekly_automation_runs",
                columns: new[] { "trading_account_id", "week_start_date" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_weekly_automation_runs_user_id_scheduled_for",
                table: "weekly_automation_runs",
                columns: new[] { "user_id", "scheduled_for" });

            migrationBuilder.CreateIndex(
                name: "ix_weekly_automation_runs_weekly_review_ai_analysis_id",
                table: "weekly_automation_runs",
                column: "weekly_review_ai_analysis_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_weekly_automation_runs_weekly_review_id",
                table: "weekly_automation_runs",
                column: "weekly_review_id");

            migrationBuilder.CreateIndex(
                name: "ix_weekly_review_automation_accounts_automation_settings_id_is",
                table: "weekly_review_automation_accounts",
                columns: new[] { "automation_settings_id", "is_enabled" });

            migrationBuilder.CreateIndex(
                name: "ix_weekly_review_automation_accounts_trading_account_id",
                table: "weekly_review_automation_accounts",
                column: "trading_account_id");

            migrationBuilder.CreateIndex(
                name: "ix_weekly_review_automation_settings_is_enabled",
                table: "weekly_review_automation_settings",
                column: "is_enabled");

            migrationBuilder.CreateIndex(
                name: "ix_weekly_review_automation_settings_user_id",
                table: "weekly_review_automation_settings",
                column: "user_id",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "notification_deliveries");

            migrationBuilder.DropTable(
                name: "scheduled_jobs");

            migrationBuilder.DropTable(
                name: "weekly_review_automation_accounts");

            migrationBuilder.DropTable(
                name: "user_notifications");

            migrationBuilder.DropTable(
                name: "weekly_review_automation_settings");

            migrationBuilder.DropTable(
                name: "weekly_automation_runs");
        }
    }
}
