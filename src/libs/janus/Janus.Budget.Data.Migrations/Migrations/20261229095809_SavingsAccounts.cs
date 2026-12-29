using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Janus.Budget.Data.Migrations.Migrations;

/// <inheritdoc />
public partial class _20261229095809_SavingsAccounts : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "savings_accounts",
            schema: "budget",
            columns: table => new
            {
                account_id = table.Column<Guid>(type: "uuid", nullable: false),
                basis = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                rate = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: true),
                rate_limit = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                base_rate = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: true),
                created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                last_updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_savings_accounts", x => x.account_id);
                table.ForeignKey(
                    name: "FK_savings_accounts_accounts_account_id",
                    column: x => x.account_id,
                    principalSchema: "budget",
                    principalTable: "accounts",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "savings_accounts",
            schema: "budget");
    }
}
