using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Janus.Budget.Data.Migrations.Migrations;

/// <inheritdoc />
public partial class _20261228035625_BrokerageAccounts : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "brokerage_accounts",
            schema: "budget",
            columns: table => new
            {
                account_id = table.Column<Guid>(type: "uuid", nullable: false),
                created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                last_updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_brokerage_accounts", x => x.account_id);
                table.ForeignKey(
                    name: "FK_brokerage_accounts_accounts_account_id",
                    column: x => x.account_id,
                    principalSchema: "budget",
                    principalTable: "accounts",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "securities",
            schema: "budget",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(51)", maxLength: 51, nullable: false),
                kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                full_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                isin = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: true),
                history_from = table.Column<DateOnly>(type: "date", nullable: true),
                history_till = table.Column<DateOnly>(type: "date", nullable: true),
                created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                last_updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_securities", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "security_prices",
            schema: "budget",
            columns: table => new
            {
                security_id = table.Column<Guid>(type: "uuid", nullable: false),
                date = table.Column<DateOnly>(type: "date", nullable: false),
                price = table.Column<decimal>(type: "numeric(20,8)", precision: 20, scale: 8, nullable: false),
                accrued_interest = table.Column<decimal>(type: "numeric(20,8)", precision: 20, scale: 8, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_security_prices", x => new { x.security_id, x.date });
                table.ForeignKey(
                    name: "FK_security_prices_securities_security_id",
                    column: x => x.security_id,
                    principalSchema: "budget",
                    principalTable: "securities",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "trades",
            schema: "budget",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                account_id = table.Column<Guid>(type: "uuid", nullable: false),
                security_id = table.Column<Guid>(type: "uuid", nullable: false),
                kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                date = table.Column<DateOnly>(type: "date", nullable: false),
                quantity = table.Column<int>(type: "integer", nullable: false),
                amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                fee = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                affects_money = table.Column<bool>(type: "boolean", nullable: false),
                created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                last_updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_trades", x => x.id);
                table.CheckConstraint("CK_trades_amounts", "quantity > 0 and amount > 0 and fee >= 0");
                table.ForeignKey(
                    name: "FK_trades_accounts_account_id",
                    column: x => x.account_id,
                    principalSchema: "budget",
                    principalTable: "accounts",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_trades_securities_security_id",
                    column: x => x.security_id,
                    principalSchema: "budget",
                    principalTable: "securities",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_securities_code",
            schema: "budget",
            table: "securities",
            column: "code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_trades_account_id",
            schema: "budget",
            table: "trades",
            column: "account_id");

        migrationBuilder.CreateIndex(
            name: "IX_trades_security_id",
            schema: "budget",
            table: "trades",
            column: "security_id");

        migrationBuilder.CreateIndex(
            name: "IX_trades_user_id_account_id_date",
            schema: "budget",
            table: "trades",
            columns: new[] { "user_id", "account_id", "date" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "brokerage_accounts",
            schema: "budget");

        migrationBuilder.DropTable(
            name: "security_prices",
            schema: "budget");

        migrationBuilder.DropTable(
            name: "trades",
            schema: "budget");

        migrationBuilder.DropTable(
            name: "securities",
            schema: "budget");
    }
}
