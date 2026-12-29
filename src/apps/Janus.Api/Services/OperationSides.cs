using Janus.Api.Statements;
using Janus.Budget.Contracts;
using Janus.Budget.Data;
using Janus.Budget.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Janus.Api.Services;

/*
 * Меняет счета операции вместе с тем, что к ним относится: ключами строк выписок, записями о погашении и поправками начальных остатков.
 * Строка выписки счёта, который в операции больше не участвует, снова становится отдельной операцией этого счёта.
 * Поправка — то, на сколько начальный остаток изменён, чтобы операция за день не позже создания счёта не меняла указанный тогда остаток.
 * Вместе с операцией она отменяется.
 */
internal sealed class OperationSides
{
    // IsIncome — на этот счёт деньги приходят.
    private sealed record Side(Guid AccountId, string? Key, decimal? Change, bool IsIncome);

    private readonly JanusBudgetContext _context;

    public OperationSides(JanusBudgetContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        _context = context;
    }

    // Готовит операцию к счетам, виду, сумме и дню из запроса. Сами они записываются после этого.
    public async Task ChangeAsync(OperationEntity operation, SaveOperationRequest request, CancellationToken cancellationToken)
    {
        Side[] sides = GetSides(operation);
        Side? source = Array.Find(sides, side => side.AccountId == request.AccountId);
        Side? target = Array.Find(sides, side => side.AccountId == request.TargetAccountId);
        (string? importKey, string? targetImportKey) = (source?.Key, target?.Key);

        // Операция, которую перенесли на другой счёт, остаётся той же строкой выписки.
        if (importKey is null && targetImportKey is null)
        {
            bool isTargetOnly = operation.ImportKey is null && request.TargetAccountId is not null;
            importKey = isTargetOnly ? null : operation.ImportKey ?? operation.TargetImportKey;
            targetImportKey = isTargetOnly ? operation.TargetImportKey : null;
        }

        Side[] released = sides.Where(side => side.Key is not null && side.Key != importKey && side.Key != targetImportKey).ToArray();
        await ReleaseSidesAsync(operation, released, cancellationToken).ConfigureAwait(false);
        await ReleaseRecordsAsync(operation, request, cancellationToken).ConfigureAwait(false);

        foreach (Side side in sides.Except(released))
        {
            await AddToOpeningAsync(side.AccountId, -side.Change, cancellationToken).ConfigureAwait(false);
        }

        // Операция, введённая вручную, меняет остаток всегда, и поправки у неё нет ни на одном счёте.
        bool isCorrected = sides.Any(side => side is { Key: null, Change: not null });
        operation.ImportKey = importKey;
        operation.TargetImportKey = targetImportKey;
        operation.OpeningChange = await GetChangeAsync(request.AccountId, source, importKey, request.Kind == OperationKind.Income).ConfigureAwait(false);
        operation.TargetOpeningChange = request.TargetAccountId is { } targetId
            ? await GetChangeAsync(targetId, target, targetImportKey, true).ConfigureAwait(false)
            : null;
        await AddToOpeningAsync(request.AccountId, operation.OpeningChange, cancellationToken).ConfigureAwait(false);
        await AddToOpeningAsync(request.TargetAccountId, operation.TargetOpeningChange, cancellationToken).ConfigureAwait(false);

        // Поправка счёта без своей строки зависит от суммы и дня, а у счёта со строкой остаётся прежней, пока деньги идут в ту же сторону.
        async Task<decimal?> GetChangeAsync(Guid accountId, Side? side, string? key, bool isIncome)
        {
            if (key is not null || request.Kind != OperationKind.Transfer)
            {
                return side?.IsIncome == isIncome ? side.Change : null;
            }

            if (side is null ? !isCorrected : side.Change is null)
            {
                return null;
            }

            AccountEntity account = await FindAccountAsync(accountId, cancellationToken).ConfigureAwait(false);

            return GetOpeningChange(account, request.Date, isIncome ? -request.Amount : request.Amount);
        }
    }

    // Возвращает начальным остаткам то, что изменили операция и записи о погашении, которые к ней относятся.
    public async Task UndoAsync(OperationEntity operation, CancellationToken cancellationToken)
    {
        foreach (Side side in GetSides(operation))
        {
            await AddToOpeningAsync(side.AccountId, -side.Change, cancellationToken).ConfigureAwait(false);
        }

        // Внутри цикла читаются счета, а соединение с базой одно, поэтому записи читаются до него.
        RepaymentRecordEntity[] records = await GetRecords(operation).ToArrayAsync(cancellationToken).ConfigureAwait(false);
        foreach (RepaymentRecordEntity record in records)
        {
            await AddToOpeningAsync(record.AccountId, -record.OpeningChange, cancellationToken).ConfigureAwait(false);
        }
    }

    // Остаток, с которым счёт создали, уже учитывает операции по этот день.
    public static decimal GetOpeningChange(AccountEntity account, DateOnly date, decimal change)
    {
        return date <= DateOnly.FromDateTime(account.CreatedAtUtc) ? change : 0;
    }

    private async Task ReleaseSidesAsync(OperationEntity operation, Side[] sides, CancellationToken cancellationToken)
    {
        if (sides.Length == 0)
        {
            return;
        }

        Dictionary<string, StatementRowEntity> rows = await LoadRowsAsync(operation, cancellationToken).ConfigureAwait(false);
        foreach (Side side in sides)
        {
            OperationEntity restored = Restore(operation, side.Key!, side.AccountId, side.IsIncome, operation.Amount, rows);

            // Если пользователь менял направление перевода, поправка к строке банка не подходит.
            if ((restored.Kind == OperationKind.Income) == side.IsIncome)
            {
                restored.OpeningChange = side.Change;
            }
            else
            {
                await AddToOpeningAsync(side.AccountId, -side.Change, cancellationToken).ConfigureAwait(false);
            }
        }

        operation.IsPending = operation.IsPending
            && rows.Any(row => sides.All(side => side.Key != row.Key) && StatementRows.IsPending(row.Value));
    }

    // Запись о погашении относится к кредитному счёту. Без него в операции она снова расход этого счёта.
    private async Task ReleaseRecordsAsync(OperationEntity operation, SaveOperationRequest request, CancellationToken cancellationToken)
    {
        RepaymentRecordEntity[] records = await GetRecords(operation)
            .Where(record => record.AccountId != request.AccountId && record.AccountId != request.TargetAccountId)
            .ToArrayAsync(cancellationToken)
            .ConfigureAwait(false);
        if (records.Length == 0)
        {
            return;
        }

        Dictionary<string, StatementRowEntity> rows = await LoadRowsAsync(operation, cancellationToken).ConfigureAwait(false);
        foreach (RepaymentRecordEntity record in records)
        {
            await AddToOpeningAsync(record.AccountId, -record.OpeningChange, cancellationToken).ConfigureAwait(false);
            Restore(operation, record.ImportKey, record.AccountId, false, record.Amount, rows);
            _context.RepaymentRecords.Remove(record);
        }
    }

    // Так решил пользователь, поэтому следующая загрузка не должна снова связать эту операцию с другими.
    private OperationEntity Restore(
        OperationEntity operation,
        string key,
        Guid accountId,
        bool isIncome,
        decimal amount,
        Dictionary<string, StatementRowEntity> rows)
    {
        StatementRowEntity? row = rows.GetValueOrDefault(key);
        OperationEntity restored = new()
        {
            Id = Guid.CreateVersion7(),
            UserId = operation.UserId,
            Kind = row?.Kind ?? (isIncome ? OperationKind.Income : OperationKind.Expense),
            Date = row?.Date ?? operation.Date,
            Amount = row?.Amount ?? amount,
            AccountId = accountId,
            Mcc = row?.Mcc,
            Title = row?.Description is { } description ? AlfaBankStatement.GetTitle(description, row.CardNumber is not null) : operation.Title,
            ImportKey = key,
            IsPending = StatementRows.IsPending(row),
            IsEdited = true,
        };
        _context.Operations.Add(restored);

        return restored;
    }

    private async Task AddToOpeningAsync(Guid? accountId, decimal? change, CancellationToken cancellationToken)
    {
        if (accountId is { } id && change is { } value && value != 0)
        {
            AccountEntity account = await FindAccountAsync(id, cancellationToken).ConfigureAwait(false);
            account.OpeningBalance += value;
        }
    }

    private Task<AccountEntity> FindAccountAsync(Guid id, CancellationToken cancellationToken)
    {
        return _context.Accounts.SingleAsync(account => account.Id == id, cancellationToken);
    }

    private IQueryable<RepaymentRecordEntity> GetRecords(OperationEntity operation)
    {
        return _context.RepaymentRecords.Where(record => record.OperationId == operation.Id);
    }

    private Task<Dictionary<string, StatementRowEntity>> LoadRowsAsync(OperationEntity operation, CancellationToken cancellationToken)
    {
        return _context.StatementRows
            .AsNoTracking()
            .Where(row => row.UserId == operation.UserId
                && (row.ImportKey == operation.ImportKey
                    || row.ImportKey == operation.TargetImportKey
                    || _context.RepaymentRecords.Any(record => record.OperationId == operation.Id && record.ImportKey == row.ImportKey)))
            .ToDictionaryAsync(row => row.ImportKey, cancellationToken);
    }

    private static Side[] GetSides(OperationEntity operation)
    {
        Side source = new(operation.AccountId, operation.ImportKey, operation.OpeningChange, operation.Kind == OperationKind.Income);

        return operation.TargetAccountId is { } targetId
            ? [source, new Side(targetId, operation.TargetImportKey, operation.TargetOpeningChange, true)]
            : [source];
    }
}
