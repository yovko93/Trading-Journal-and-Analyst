using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace TradingCoach.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddIdentityAndBrokerImportWorkflow : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_import_batches_trading_account_id_file_hash",
                table: "import_batches");

            migrationBuilder.AddColumn<Guid>(
                name: "imported_execution_id",
                table: "trade_executions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "created_executions",
                table: "import_batches",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "created_trades",
                table: "import_batches",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "identity_roles",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    normalized_name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    concurrency_stamp = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_identity_roles", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "identity_users",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    last_login_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    user_name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    normalized_user_name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    normalized_email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    email_confirmed = table.Column<bool>(type: "boolean", nullable: false),
                    password_hash = table.Column<string>(type: "text", nullable: true),
                    security_stamp = table.Column<string>(type: "text", nullable: true),
                    concurrency_stamp = table.Column<string>(type: "text", nullable: true),
                    phone_number = table.Column<string>(type: "text", nullable: true),
                    phone_number_confirmed = table.Column<bool>(type: "boolean", nullable: false),
                    two_factor_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    lockout_end = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    lockout_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    access_failed_count = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_identity_users", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "import_row_errors",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    import_batch_id = table.Column<Guid>(type: "uuid", nullable: false),
                    source_row_number = table.Column<int>(type: "integer", nullable: false),
                    error_code = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    error_message = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    raw_data_json = table.Column<string>(type: "jsonb", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_import_row_errors", x => x.id);
                    table.CheckConstraint("ck_import_row_errors_source_row_positive", "source_row_number > 0");
                    table.ForeignKey(
                        name: "fk_import_row_errors_import_batches_import_batch_id",
                        column: x => x.import_batch_id,
                        principalTable: "import_batches",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "imported_executions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    import_batch_id = table.Column<Guid>(type: "uuid", nullable: false),
                    trading_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    source_row_number = table.Column<int>(type: "integer", nullable: false),
                    instrument = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    contract_symbol = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: true),
                    side = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    price = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false),
                    quantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    executed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    commission = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false),
                    fees = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false),
                    external_execution_id = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    external_order_id = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    source_execution_key = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    source_row_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    trade_id = table.Column<Guid>(type: "uuid", nullable: true),
                    trade_execution_id = table.Column<Guid>(type: "uuid", nullable: true),
                    error_code = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    error_message = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    raw_data_json = table.Column<string>(type: "jsonb", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    processed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_imported_executions", x => x.id);
                    table.CheckConstraint("ck_imported_executions_costs_non_negative", "commission >= 0 AND fees >= 0");
                    table.CheckConstraint("ck_imported_executions_price_positive", "price > 0");
                    table.CheckConstraint("ck_imported_executions_quantity_positive", "quantity > 0");
                    table.CheckConstraint("ck_imported_executions_source_row_positive", "source_row_number > 0");
                    table.ForeignKey(
                        name: "fk_imported_executions_import_batches_import_batch_id",
                        column: x => x.import_batch_id,
                        principalTable: "import_batches",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_imported_executions_trade_executions_trade_execution_id",
                        column: x => x.trade_execution_id,
                        principalTable: "trade_executions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "fk_imported_executions_trades_trade_id",
                        column: x => x.trade_id,
                        principalTable: "trades",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_imported_executions_trading_accounts_trading_account_id",
                        column: x => x.trading_account_id,
                        principalTable: "trading_accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "identity_role_claims",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    role_id = table.Column<Guid>(type: "uuid", nullable: false),
                    claim_type = table.Column<string>(type: "text", nullable: true),
                    claim_value = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_identity_role_claims", x => x.id);
                    table.ForeignKey(
                        name: "fk_identity_role_claims_identity_roles_role_id",
                        column: x => x.role_id,
                        principalTable: "identity_roles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "identity_user_claims",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    claim_type = table.Column<string>(type: "text", nullable: true),
                    claim_value = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_identity_user_claims", x => x.id);
                    table.ForeignKey(
                        name: "fk_identity_user_claims_identity_users_user_id",
                        column: x => x.user_id,
                        principalTable: "identity_users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "identity_user_logins",
                columns: table => new
                {
                    login_provider = table.Column<string>(type: "text", nullable: false),
                    provider_key = table.Column<string>(type: "text", nullable: false),
                    provider_display_name = table.Column<string>(type: "text", nullable: true),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_identity_user_logins", x => new { x.login_provider, x.provider_key });
                    table.ForeignKey(
                        name: "fk_identity_user_logins_identity_users_user_id",
                        column: x => x.user_id,
                        principalTable: "identity_users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "identity_user_roles",
                columns: table => new
                {
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    role_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_identity_user_roles", x => new { x.user_id, x.role_id });
                    table.ForeignKey(
                        name: "fk_identity_user_roles_identity_roles_role_id",
                        column: x => x.role_id,
                        principalTable: "identity_roles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_identity_user_roles_identity_users_user_id",
                        column: x => x.user_id,
                        principalTable: "identity_users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "identity_user_tokens",
                columns: table => new
                {
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    login_provider = table.Column<string>(type: "text", nullable: false),
                    name = table.Column<string>(type: "text", nullable: false),
                    value = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_identity_user_tokens", x => new { x.user_id, x.login_provider, x.name });
                    table.ForeignKey(
                        name: "fk_identity_user_tokens_identity_users_user_id",
                        column: x => x.user_id,
                        principalTable: "identity_users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_trades_trading_account_id_contract_symbol",
                table: "trades",
                columns: new[] { "trading_account_id", "contract_symbol" },
                filter: "status = 'Open'");

            migrationBuilder.CreateIndex(
                name: "ix_trades_trading_account_id_contract_symbol_opened_at",
                table: "trades",
                columns: new[] { "trading_account_id", "contract_symbol", "opened_at" });

            migrationBuilder.CreateIndex(
                name: "ix_trade_executions_imported_execution_id",
                table: "trade_executions",
                column: "imported_execution_id");

            migrationBuilder.CreateIndex(
                name: "ix_import_batches_status",
                table: "import_batches",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "ix_import_batches_trading_account_id_source_file_hash",
                table: "import_batches",
                columns: new[] { "trading_account_id", "source", "file_hash" },
                unique: true,
                filter: "file_hash IS NOT NULL AND status <> 'Failed'");

            migrationBuilder.CreateIndex(
                name: "ix_identity_role_claims_role_id",
                table: "identity_role_claims",
                column: "role_id");

            migrationBuilder.CreateIndex(
                name: "RoleNameIndex",
                table: "identity_roles",
                column: "normalized_name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_identity_user_claims_user_id",
                table: "identity_user_claims",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ix_identity_user_logins_user_id",
                table: "identity_user_logins",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ix_identity_user_roles_role_id",
                table: "identity_user_roles",
                column: "role_id");

            migrationBuilder.CreateIndex(
                name: "EmailIndex",
                table: "identity_users",
                column: "normalized_email");

            migrationBuilder.CreateIndex(
                name: "UserNameIndex",
                table: "identity_users",
                column: "normalized_user_name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_import_row_errors_import_batch_id_source_row_number",
                table: "import_row_errors",
                columns: new[] { "import_batch_id", "source_row_number" });

            migrationBuilder.CreateIndex(
                name: "ix_imported_executions_import_batch_id_source_row_number",
                table: "imported_executions",
                columns: new[] { "import_batch_id", "source_row_number" });

            migrationBuilder.CreateIndex(
                name: "ix_imported_executions_source_execution_key",
                table: "imported_executions",
                column: "source_execution_key");

            migrationBuilder.CreateIndex(
                name: "ix_imported_executions_trade_execution_id",
                table: "imported_executions",
                column: "trade_execution_id");

            migrationBuilder.CreateIndex(
                name: "ix_imported_executions_trade_id",
                table: "imported_executions",
                column: "trade_id");

            migrationBuilder.CreateIndex(
                name: "ix_imported_executions_trading_account_id_contract_symbol_exec",
                table: "imported_executions",
                columns: new[] { "trading_account_id", "contract_symbol", "executed_at" });

            migrationBuilder.CreateIndex(
                name: "ix_imported_executions_trading_account_id_source_execution_key",
                table: "imported_executions",
                columns: new[] { "trading_account_id", "source_execution_key" },
                unique: true,
                filter: "status <> 'Duplicate'");

            migrationBuilder.Sql(
                """
                INSERT INTO identity_users
                    (id, created_at, email_confirmed, phone_number_confirmed,
                     two_factor_enabled, lockout_enabled, access_failed_count)
                SELECT legacy.user_id, NOW(), FALSE, FALSE, FALSE, TRUE, 0
                FROM (
                    SELECT user_id FROM trading_accounts
                    UNION
                    SELECT user_id FROM tags
                ) AS legacy
                ON CONFLICT (id) DO NOTHING;
                """);

            migrationBuilder.AddForeignKey(
                name: "fk_tags_identity_users_user_id",
                table: "tags",
                column: "user_id",
                principalTable: "identity_users",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_trade_executions_imported_executions_imported_execution_id",
                table: "trade_executions",
                column: "imported_execution_id",
                principalTable: "imported_executions",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_trading_accounts_identity_users_user_id",
                table: "trading_accounts",
                column: "user_id",
                principalTable: "identity_users",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_tags_identity_users_user_id",
                table: "tags");

            migrationBuilder.DropForeignKey(
                name: "fk_trade_executions_imported_executions_imported_execution_id",
                table: "trade_executions");

            migrationBuilder.DropForeignKey(
                name: "fk_trading_accounts_identity_users_user_id",
                table: "trading_accounts");

            migrationBuilder.DropTable(
                name: "identity_role_claims");

            migrationBuilder.DropTable(
                name: "identity_user_claims");

            migrationBuilder.DropTable(
                name: "identity_user_logins");

            migrationBuilder.DropTable(
                name: "identity_user_roles");

            migrationBuilder.DropTable(
                name: "identity_user_tokens");

            migrationBuilder.DropTable(
                name: "import_row_errors");

            migrationBuilder.DropTable(
                name: "imported_executions");

            migrationBuilder.DropTable(
                name: "identity_roles");

            migrationBuilder.DropTable(
                name: "identity_users");

            migrationBuilder.DropIndex(
                name: "ix_trades_trading_account_id_contract_symbol",
                table: "trades");

            migrationBuilder.DropIndex(
                name: "ix_trades_trading_account_id_contract_symbol_opened_at",
                table: "trades");

            migrationBuilder.DropIndex(
                name: "ix_trade_executions_imported_execution_id",
                table: "trade_executions");

            migrationBuilder.DropIndex(
                name: "ix_import_batches_status",
                table: "import_batches");

            migrationBuilder.DropIndex(
                name: "ix_import_batches_trading_account_id_source_file_hash",
                table: "import_batches");

            migrationBuilder.DropColumn(
                name: "imported_execution_id",
                table: "trade_executions");

            migrationBuilder.DropColumn(
                name: "created_executions",
                table: "import_batches");

            migrationBuilder.DropColumn(
                name: "created_trades",
                table: "import_batches");

            migrationBuilder.CreateIndex(
                name: "ix_import_batches_trading_account_id_file_hash",
                table: "import_batches",
                columns: new[] { "trading_account_id", "file_hash" },
                unique: true,
                filter: "file_hash IS NOT NULL");
        }
    }
}
