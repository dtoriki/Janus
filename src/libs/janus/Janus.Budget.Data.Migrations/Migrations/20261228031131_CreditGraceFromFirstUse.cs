using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Janus.Budget.Data.Migrations.Migrations;

/// <inheritdoc />
public partial class _20261228031131_CreditGraceFromFirstUse : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "grace_start",
            schema: "budget",
            table: "credit_accounts");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "grace_start",
            schema: "budget",
            table: "credit_accounts",
            type: "character varying(16)",
            maxLength: 16,
            nullable: false,
            defaultValue: "");
    }
}
