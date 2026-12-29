using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Janus.Budget.Data.Migrations.Migrations;

/// <inheritdoc />
public partial class _20261229224215_TransferCorrections : Migration
{
    // Запись о погашении присоединялась уже после создания счёта, поэтому её поправка известна точно.
    private const string FILL_RECORDS = """
        update budget.repayment_records record
        set account_id = coalesce(operation.target_account_id, operation.account_id)
        from budget.operations operation
        where operation.id = record.operation_id;

        update budget.repayment_records record
        set account_id = source.account_id,
            opening_change = case when source.date <= (account.created_at_utc at time zone 'UTC')::date then -record.amount else 0 end
        from budget.statement_rows source
        join budget.accounts account on account.id = source.account_id
        where source.user_id = record.user_id and source.import_key = record.import_key;
        """;

    // Операции без ключа введены вручную. Время создания и изменения новой записи ставится не одновременно, отсюда пять секунд.
    private const string FILL_EDITED = """
        update budget.operations
        set is_edited = last_updated_at_utc - created_at_utc >= interval '5 seconds' or (import_key is null and target_import_key is null);
        """;

    /*
     * Поправка известна точно, только если перевод после загрузки не меняли, а второй счёт к тому времени уже был.
     * У счёта, созданного той же загрузкой, время создания совпадает с операцией, и поправки нет. Остальные остаются без неё.
     */
    private const string FILL_CORRECTIONS = """
        update budget.operations operation
        set target_opening_change = case when operation.date <= (account.created_at_utc at time zone 'UTC')::date then -operation.amount else 0 end
        from budget.accounts account
        where account.id = operation.target_account_id
            and account.created_at_utc < operation.created_at_utc
            and operation.kind = 'Transfer'
            and operation.import_key is not null
            and operation.target_import_key is null
            and not operation.is_edited;

        update budget.operations operation
        set opening_change = case when operation.date <= (account.created_at_utc at time zone 'UTC')::date then operation.amount else 0 end
        from budget.accounts account
        where account.id = operation.account_id
            and account.created_at_utc < operation.created_at_utc
            and operation.kind = 'Transfer'
            and operation.import_key is null
            and operation.target_import_key is not null
            and not operation.is_edited;
        """;

    // Свой ключ операции заменён ключом второй стороны. Он возвращается, если строка выписки, которая ни к чему не относится, подходит одна к одной.
    private const string FIND_LOST_KEYS = """
        with candidates as (
            select operation.id,
                source.import_key,
                count(*) over (partition by operation.id) as row_count,
                count(*) over (partition by source.user_id, source.import_key) as operation_count
            from budget.operations operation
            join budget.statement_rows source on source.user_id = operation.user_id
                and source.account_id = operation.account_id
                and source.kind = operation.kind
                and source.date = operation.date
                and source.amount = operation.amount
            where operation.kind <> 'Transfer'
                and operation.import_key = operation.target_import_key
                and not exists (
                    select 1
                    from budget.operations other
                    where other.user_id = source.user_id and source.import_key in (other.import_key, other.target_import_key))
                and not exists (
                    select 1
                    from budget.repayment_records record
                    where record.user_id = source.user_id and record.import_key = source.import_key))
        update budget.operations operation
        set import_key = candidates.import_key
        from candidates
        where candidates.id = operation.id and candidates.row_count = 1 and candidates.operation_count = 1;
        """;

    // Вторая сторона бывшего перевода снова становится операцией своего счёта.
    private const string RETURN_SIDES = """
        insert into budget.operations (
            id, user_id, kind, date, amount, account_id, mcc, title, import_key, is_pending, is_trade, is_edited, created_at_utc, last_updated_at_utc)
        select gen_random_uuid(), source.user_id, source.kind, source.date, source.amount, source.account_id, source.mcc, operation.title,
            source.import_key, coalesce(source.status = 'В обработке', false), false, true, now(), now()
        from budget.operations operation
        join budget.statement_rows source on source.user_id = operation.user_id and source.import_key = operation.target_import_key
        where operation.kind <> 'Transfer'
            and operation.import_key <> operation.target_import_key
            and not exists (
                select 1
                from budget.operations other
                where other.user_id = source.user_id and other.import_key = source.import_key);
        """;

    private const string CLEAR_TARGET_KEYS = """
        update budget.operations
        set import_key = coalesce(import_key, target_import_key), target_import_key = null
        where kind <> 'Transfer' and target_import_key is not null;
        """;

    // Запись о погашении относится к кредитному счёту. Если его в операции больше нет, она снова расход этого счёта.
    private const string RETURN_RECORDS = """
        create temporary table detached_records on commit drop as
        select record.user_id, record.import_key, record.account_id, record.opening_change
        from budget.repayment_records record
        join budget.operations operation on operation.id = record.operation_id
        join budget.statement_rows source on source.user_id = record.user_id and source.import_key = record.import_key
        where record.account_id <> operation.account_id and record.account_id is distinct from operation.target_account_id;

        insert into budget.operations (
            id, user_id, kind, date, amount, account_id, mcc, title, import_key, is_pending, is_trade, is_edited, created_at_utc, last_updated_at_utc)
        select gen_random_uuid(), source.user_id, source.kind, source.date, source.amount, source.account_id, source.mcc, left(source.description, 80),
            source.import_key, false, false, true, now(), now()
        from detached_records record
        join budget.statement_rows source on source.user_id = record.user_id and source.import_key = record.import_key;

        update budget.accounts account
        set opening_balance = account.opening_balance - changes.amount
        from (select account_id, sum(opening_change) as amount from detached_records group by account_id) changes
        where changes.account_id = account.id;

        delete from budget.repayment_records record
        using detached_records detached
        where detached.user_id = record.user_id and detached.import_key = record.import_key;

        drop table detached_records;
        """;

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "account_id",
            schema: "budget",
            table: "repayment_records",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<decimal>(
            name: "opening_change",
            schema: "budget",
            table: "repayment_records",
            type: "numeric(18,2)",
            precision: 18,
            scale: 2,
            nullable: false,
            defaultValue: 0m);

        migrationBuilder.AddColumn<bool>(
            name: "is_edited",
            schema: "budget",
            table: "operations",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<decimal>(
            name: "opening_change",
            schema: "budget",
            table: "operations",
            type: "numeric(18,2)",
            precision: 18,
            scale: 2,
            nullable: true);

        migrationBuilder.AddColumn<decimal>(
            name: "target_opening_change",
            schema: "budget",
            table: "operations",
            type: "numeric(18,2)",
            precision: 18,
            scale: 2,
            nullable: true);

        migrationBuilder.Sql(FILL_RECORDS);
        migrationBuilder.Sql(FILL_EDITED);
        migrationBuilder.Sql(FILL_CORRECTIONS);
        migrationBuilder.Sql(FIND_LOST_KEYS);
        migrationBuilder.Sql(RETURN_SIDES);
        migrationBuilder.Sql(CLEAR_TARGET_KEYS);
        migrationBuilder.Sql(RETURN_RECORDS);

        migrationBuilder.AlterColumn<Guid>(
            name: "account_id",
            schema: "budget",
            table: "repayment_records",
            type: "uuid",
            nullable: false,
            oldClrType: typeof(Guid),
            oldType: "uuid",
            oldNullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_repayment_records_account_id",
            schema: "budget",
            table: "repayment_records",
            column: "account_id");

        migrationBuilder.AddCheckConstraint(
            name: "CK_operations_target_import_key",
            schema: "budget",
            table: "operations",
            sql: "(kind = 'Transfer' or (target_import_key is null and target_opening_change is null)) and (import_key is null or target_import_key is null or import_key <> target_import_key)");

        migrationBuilder.AddForeignKey(
            name: "FK_repayment_records_accounts_account_id",
            schema: "budget",
            table: "repayment_records",
            column: "account_id",
            principalSchema: "budget",
            principalTable: "accounts",
            principalColumn: "id",
            onDelete: ReferentialAction.Cascade);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_repayment_records_accounts_account_id",
            schema: "budget",
            table: "repayment_records");

        migrationBuilder.DropIndex(
            name: "IX_repayment_records_account_id",
            schema: "budget",
            table: "repayment_records");

        migrationBuilder.DropCheckConstraint(
            name: "CK_operations_target_import_key",
            schema: "budget",
            table: "operations");

        migrationBuilder.DropColumn(
            name: "account_id",
            schema: "budget",
            table: "repayment_records");

        migrationBuilder.DropColumn(
            name: "opening_change",
            schema: "budget",
            table: "repayment_records");

        migrationBuilder.DropColumn(
            name: "is_edited",
            schema: "budget",
            table: "operations");

        migrationBuilder.DropColumn(
            name: "opening_change",
            schema: "budget",
            table: "operations");

        migrationBuilder.DropColumn(
            name: "target_opening_change",
            schema: "budget",
            table: "operations");
    }
}
