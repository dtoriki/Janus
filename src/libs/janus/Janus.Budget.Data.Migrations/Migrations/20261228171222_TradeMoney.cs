using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Janus.Budget.Data.Migrations.Migrations;

/// <inheritdoc />
public partial class _20261228171222_TradeMoney : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "is_trade",
            schema: "budget",
            table: "operations",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddCheckConstraint(
            name: "CK_operations_trade",
            schema: "budget",
            table: "operations",
            sql: "not is_trade or (kind <> 'Transfer' and category_id is null and mcc is null and external_account_number is null)");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "CK_operations_trade",
            schema: "budget",
            table: "operations");

        migrationBuilder.DropColumn(
            name: "is_trade",
            schema: "budget",
            table: "operations");
    }
}
