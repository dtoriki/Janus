using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Janus.Budget.Data.Migrations.Migrations;

/// <inheritdoc />
public partial class _20261228150635_StatementRows : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "contract_accounts",
            schema: "budget",
            columns: table => new
            {
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                contract_number = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                account_id = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_contract_accounts", x => new { x.user_id, x.contract_number });
                table.ForeignKey(
                    name: "FK_contract_accounts_accounts_account_id",
                    column: x => x.account_id,
                    principalSchema: "budget",
                    principalTable: "accounts",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "statement_rows",
            schema: "budget",
            columns: table => new
            {
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                import_key = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                account_id = table.Column<Guid>(type: "uuid", nullable: false),
                account_number = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                account_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                date = table.Column<DateOnly>(type: "date", nullable: false),
                posted_on = table.Column<DateOnly>(type: "date", nullable: true),
                amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                currency = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                card_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                card_number = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                status = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                category = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                mcc = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: true),
                cashback = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                cashback_unit = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                comment = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                contract_number = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                contract_date = table.Column<DateOnly>(type: "date", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_statement_rows", x => new { x.user_id, x.import_key });
                table.ForeignKey(
                    name: "FK_statement_rows_accounts_account_id",
                    column: x => x.account_id,
                    principalSchema: "budget",
                    principalTable: "accounts",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_contract_accounts_account_id",
            schema: "budget",
            table: "contract_accounts",
            column: "account_id");

        migrationBuilder.CreateIndex(
            name: "IX_statement_rows_account_id",
            schema: "budget",
            table: "statement_rows",
            column: "account_id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "contract_accounts",
            schema: "budget");

        migrationBuilder.DropTable(
            name: "statement_rows",
            schema: "budget");
    }
}
