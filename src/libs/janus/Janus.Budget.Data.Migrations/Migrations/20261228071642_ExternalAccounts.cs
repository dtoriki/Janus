using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Janus.Budget.Data.Migrations.Migrations;

/// <inheritdoc />
public partial class _20261228071642_ExternalAccounts : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "CK_operations_kind",
            schema: "budget",
            table: "operations");

        migrationBuilder.AddColumn<string>(
            name: "external_account_number",
            schema: "budget",
            table: "operations",
            type: "character varying(20)",
            maxLength: 20,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "target_import_key",
            schema: "budget",
            table: "operations",
            type: "character varying(64)",
            maxLength: 64,
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_operations_user_id_target_import_key",
            schema: "budget",
            table: "operations",
            columns: new[] { "user_id", "target_import_key" },
            unique: true);

        migrationBuilder.AddCheckConstraint(
            name: "CK_operations_kind",
            schema: "budget",
            table: "operations",
            sql: "(kind = 'Transfer' and target_account_id is not null and target_account_id <> account_id and category_id is null and mcc is null and external_account_number is null) or (kind <> 'Transfer' and target_account_id is null and (external_account_number is null or (category_id is null and mcc is null)))");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_operations_user_id_target_import_key",
            schema: "budget",
            table: "operations");

        migrationBuilder.DropCheckConstraint(
            name: "CK_operations_kind",
            schema: "budget",
            table: "operations");

        migrationBuilder.DropColumn(
            name: "external_account_number",
            schema: "budget",
            table: "operations");

        migrationBuilder.DropColumn(
            name: "target_import_key",
            schema: "budget",
            table: "operations");

        migrationBuilder.AddCheckConstraint(
            name: "CK_operations_kind",
            schema: "budget",
            table: "operations",
            sql: "(kind = 'Transfer' and target_account_id is not null and target_account_id <> account_id and category_id is null and mcc is null) or (kind <> 'Transfer' and target_account_id is null)");
    }
}
