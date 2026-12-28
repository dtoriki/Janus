using Janus.Budget.Contracts;
using Janus.Budget.Data;
using Janus.Budget.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Janus.Api.Services;

/*
 * Ищет среди всех операций одного пользователя, включая плановые. Операция подходит, если каждое слово найдено
 * в её названии, категории, названии счёта, названии или коде MCC, номере чужого счёта либо в сумме.
 */
internal sealed class OperationSearcher
{
    private readonly JanusBudgetContext _context;
    private readonly BudgetReader _reader;

    public OperationSearcher(JanusBudgetContext context, BudgetReader reader)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(reader);

        _context = context;
        _reader = reader;
    }

    public async Task<OperationSearchResult> SearchAsync(Guid userId, string text, int skip, int limit, CancellationToken cancellationToken)
    {
        string[] words = SearchText.SplitWords(text);
        if (words.Length == 0)
        {
            return new OperationSearchResult(0, 0m, 0m, []);
        }

        IQueryable<OperationEntity> operations = _context.Operations
            .AsNoTracking()
            .Where(operation => operation.UserId == userId);

        foreach (string word in words)
        {
            operations = FilterByWord(operations, userId, word);
        }

        var totals = await operations
            .GroupBy(operation => operation.ExternalAccountNumber != null || operation.IsTrade ? OperationKind.Transfer : operation.Kind)
            .Select(group => new { Kind = group.Key, Count = group.Count(), Amount = group.Sum(operation => operation.Amount) })
            .ToArrayAsync(cancellationToken)
            .ConfigureAwait(false);

        // У операций из одной выписки время создания общее, а Id растёт в порядке выписки.
        OperationDetails[] found = await operations
            .OrderByDescending(operation => operation.Date)
            .ThenByDescending(operation => operation.CreatedAtUtc)
            .ThenByDescending(operation => operation.Id)
            .Skip(skip)
            .Take(limit)
            .Select(operation => new OperationDetails(
                operation.Id,
                operation.Kind,
                operation.Date,
                operation.Amount,
                operation.AccountId,
                operation.TargetAccountId,
                operation.Category!.Name,
                operation.Mcc,
                operation.Title,
                operation.ExternalAccountNumber,
                operation.IsTrade))
            .ToArrayAsync(cancellationToken)
            .ConfigureAwait(false);
        Func<OperationDetails, OperationDetails> extend = await _reader.LoadOperationsAsync(userId, cancellationToken).ConfigureAwait(false);

        return new OperationSearchResult(
            totals.Sum(total => total.Count),
            totals.Where(total => total.Kind == OperationKind.Income).Sum(total => total.Amount),
            totals.Where(total => total.Kind == OperationKind.Expense).Sum(total => total.Amount),
            found.Select(extend).ToArray());
    }

    private IQueryable<OperationEntity> FilterByWord(IQueryable<OperationEntity> operations, Guid userId, string word)
    {
        // Подзапросы выполняет база: счетов у пользователя немного, а справочник MCC общий.
        IQueryable<Guid> accounts = _context.Accounts
            .Where(account => account.UserId == userId && account.Name.ToLower().Replace("ё", "е").Contains(word))
            .Select(account => account.Id);
        IQueryable<string> mccs = _context.Mccs
            .Where(mcc => mcc.Code == word
                || mcc.Name.ToLower().Replace("ё", "е").Contains(word)
                || mcc.EnglishName.ToLower().Contains(word))
            .Select(mcc => mcc.Code);
        (decimal From, decimal To)? amounts = SearchText.FindAmounts(word);
        bool isAmount = amounts is not null;
        decimal from = amounts?.From ?? 0m;
        decimal to = amounts?.To ?? 0m;

        return operations.Where(operation =>
            operation.Title!.ToLower().Replace("ё", "е").Contains(word)
            || operation.Category!.Name.ToLower().Replace("ё", "е").Contains(word)
            || operation.Mcc == word
            || mccs.Contains(operation.Mcc!)
            || accounts.Contains(operation.AccountId)
            || accounts.Contains(operation.TargetAccountId!.Value)
            || operation.ExternalAccountNumber!.Contains(word)
            || (isAmount && operation.Amount >= from && operation.Amount < to));
    }
}
