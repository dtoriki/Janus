using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Janus.Budget.Data.Migrations.Migrations;

/// <inheritdoc />
public partial class _20261228080934_RepaymentRecords : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "repayment_records",
            schema: "budget",
            columns: table => new
            {
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                import_key = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                operation_id = table.Column<Guid>(type: "uuid", nullable: false),
                amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_repayment_records", x => new { x.user_id, x.import_key });
                table.ForeignKey(
                    name: "FK_repayment_records_operations_operation_id",
                    column: x => x.operation_id,
                    principalSchema: "budget",
                    principalTable: "operations",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_repayment_records_operation_id",
            schema: "budget",
            table: "repayment_records",
            column: "operation_id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "repayment_records",
            schema: "budget");
    }
}
