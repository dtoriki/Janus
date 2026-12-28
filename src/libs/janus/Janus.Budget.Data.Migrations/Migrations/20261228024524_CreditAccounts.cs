using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Janus.Budget.Data.Migrations.Migrations;

/// <inheritdoc />
public partial class _20261228024524_CreditAccounts : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "credit_accounts",
            schema: "budget",
            columns: table => new
            {
                account_id = table.Column<Guid>(type: "uuid", nullable: false),
                credit_limit = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                grace_days = table.Column<int>(type: "integer", nullable: true),
                grace_start = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                grace_ends_on = table.Column<DateOnly>(type: "date", nullable: true),
                grace_end_set_on = table.Column<DateOnly>(type: "date", nullable: true),
                created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                last_updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_credit_accounts", x => x.account_id);
                table.ForeignKey(
                    name: "FK_credit_accounts_accounts_account_id",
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
            name: "credit_accounts",
            schema: "budget");
    }
}
