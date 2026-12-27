using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Janus.Budget.Data.Migrations.Migrations;

/// <inheritdoc />
public partial class _20261226194434_StatementImport : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "import_key",
            schema: "budget",
            table: "operations",
            type: "character varying(64)",
            maxLength: 64,
            nullable: true);

        migrationBuilder.AddColumn<bool>(
            name: "is_pending",
            schema: "budget",
            table: "operations",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<string>(
            name: "bank",
            schema: "budget",
            table: "accounts",
            type: "character varying(32)",
            maxLength: 32,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "bank_account_digits",
            schema: "budget",
            table: "accounts",
            type: "character varying(4)",
            maxLength: 4,
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_operations_user_id_import_key",
            schema: "budget",
            table: "operations",
            columns: new[] { "user_id", "import_key" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_operations_user_id_import_key",
            schema: "budget",
            table: "operations");

        migrationBuilder.DropColumn(
            name: "import_key",
            schema: "budget",
            table: "operations");

        migrationBuilder.DropColumn(
            name: "is_pending",
            schema: "budget",
            table: "operations");

        migrationBuilder.DropColumn(
            name: "bank",
            schema: "budget",
            table: "accounts");

        migrationBuilder.DropColumn(
            name: "bank_account_digits",
            schema: "budget",
            table: "accounts");
    }
}
