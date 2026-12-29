using Janus.Api.Statements;
using Janus.Budget.Contracts;
using Janus.Budget.Data;
using Janus.Budget.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Janus.Api.Services;

/*
 * Хранит строки выписок пользователя такими, какими их дал банк. Повторная загрузка дополняет строки, которых ещё нет,
 * и обновляет остальные: у проведённой операции меняется статус, а комментарий пользователь может вписать в банке позже.
 */
internal sealed class StatementRows
{
    private readonly JanusBudgetContext _context;
    private readonly Dictionary<string, StatementRowEntity> _rows;

    private StatementRows(JanusBudgetContext context, Dictionary<string, StatementRowEntity> rows)
    {
        _context = context;
        _rows = rows;
    }

    public static async Task<StatementRows> LoadAsync(JanusBudgetContext context, Guid userId, CancellationToken cancellationToken)
    {
        Dictionary<string, StatementRowEntity> rows = await context.StatementRows
            .Where(row => row.UserId == userId)
            .ToDictionaryAsync(row => row.ImportKey, cancellationToken)
            .ConfigureAwait(false);

        return new StatementRows(context, rows);
    }

    public void Save(AccountEntity account, StatementOperation operation)
    {
        if (!_rows.TryGetValue(operation.Key, out StatementRowEntity? row))
        {
            row = new StatementRowEntity() { UserId = account.UserId, ImportKey = operation.Key };
            _rows.Add(operation.Key, row);
            _context.StatementRows.Add(row);
        }

        row.AccountId = account.Id;
        row.AccountNumber = operation.AccountNumber;
        row.AccountName = operation.Row.AccountName;
        row.Kind = operation.Kind;
        row.Date = operation.Date;
        row.PostedOn = operation.Row.PostedOn;
        row.Amount = operation.Amount;
        row.Currency = operation.Row.Currency;
        row.Description = operation.Row.Description;
        row.CardName = operation.Row.CardName;
        row.CardNumber = operation.Row.CardNumber;
        row.Status = operation.Row.Status;
        row.Category = operation.Row.Category;
        row.Mcc = operation.Mcc;
        row.Cashback = operation.Row.Cashback;
        row.CashbackUnit = operation.Row.CashbackUnit;
        row.Comment = operation.Row.Comment;
        row.ContractNumber = operation.Row.ContractNumber;
        row.ContractDate = operation.Row.ContractDate;
    }

    // Удаляет строку, которой в выписке больше нет.
    public void Remove(string? key)
    {
        if (key is not null && _rows.Remove(key, out StatementRowEntity? row))
        {
            _context.StatementRows.Remove(row);
        }
    }

    // Возвращает строку по ключу или null.
    public StatementRowEntity? Find(string? key)
    {
        return key is null ? null : _rows.GetValueOrDefault(key);
    }

    public bool HasRows(Guid accountId)
    {
        return _rows.Values.Any(row => row.AccountId == accountId);
    }

    /*
     * Возвращает кредитный счёт для каждого договора, о погашении долга по которому банк пишет в выписке этого счёта.
     * Договор, который встретился на двух счетах, пропускается.
     */
    public Dictionary<string, Guid> FindContractAccounts(IReadOnlySet<Guid> creditIds)
    {
        return _rows.Values
            .Where(row => row.ContractNumber is not null
                && row.Kind == OperationKind.Expense
                && creditIds.Contains(row.AccountId)
                && AlfaBankStatement.IsRepaymentRecord(row.Description))
            .GroupBy(row => row.ContractNumber!, row => row.AccountId)
            .Where(contract => contract.Distinct().Count() == 1)
            .ToDictionary(contract => contract.Key, contract => contract.First());
    }

    // Возвращает номер договора строки или null.
    public string? FindContract(string? key)
    {
        return Find(key)?.ContractNumber;
    }

    public static bool IsPending(StatementRowEntity? row)
    {
        return AlfaBankStatement.IsPending(row?.Status);
    }
}
