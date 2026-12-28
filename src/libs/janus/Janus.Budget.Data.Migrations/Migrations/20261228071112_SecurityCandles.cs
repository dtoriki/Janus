using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Janus.Budget.Data.Migrations.Migrations;

/// <inheritdoc />
public partial class _20261228071112_SecurityCandles : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // У сохранённых дней известно только закрытие. История загружается с биржи заново, уже со всеми ценами.
        migrationBuilder.Sql("DELETE FROM budget.security_prices;");
        migrationBuilder.Sql("UPDATE budget.securities SET history_from = NULL, history_till = NULL;");

        migrationBuilder.AddColumn<decimal>(
            name: "high",
            schema: "budget",
            table: "security_prices",
            type: "numeric(20,8)",
            precision: 20,
            scale: 8,
            nullable: false,
            defaultValue: 0m);

        migrationBuilder.AddColumn<decimal>(
            name: "low",
            schema: "budget",
            table: "security_prices",
            type: "numeric(20,8)",
            precision: 20,
            scale: 8,
            nullable: false,
            defaultValue: 0m);

        migrationBuilder.AddColumn<decimal>(
            name: "open",
            schema: "budget",
            table: "security_prices",
            type: "numeric(20,8)",
            precision: 20,
            scale: 8,
            nullable: false,
            defaultValue: 0m);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "high",
            schema: "budget",
            table: "security_prices");

        migrationBuilder.DropColumn(
            name: "low",
            schema: "budget",
            table: "security_prices");

        migrationBuilder.DropColumn(
            name: "open",
            schema: "budget",
            table: "security_prices");
    }
}
