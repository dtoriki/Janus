using System.Runtime.CompilerServices;
using Janus.Budget.Contracts;
using Janus.Budget.Data;
using Janus.Budget.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Janus.Api.Services;

/*
 * Считает остатки и отчёты одного пользователя. Каждый запрос отбирает строки по владельцу.
 * Остаток на день — начальные остатки счетов и все операции по этот день включительно.
 * Общий остаток складывается только из своих денег. Какие счета в него не входят и чем их дополнить, решают виды счетов.
 * Наборы строк читаются из базы по мере выдачи, без промежуточного массива.
 */
internal sealed class BudgetReader
{
    private sealed class OperationTotal
    {
        public OperationKind Kind { get; init; }

        public string? Category { get; init; }

        public string? Mcc { get; init; }

        public string? Title { get; init; }

        public decimal Amount { get; init; }
    }

    private readonly JanusBudgetContext _context;
    private readonly IAccountKind[] _kinds;

    public BudgetReader(JanusBudgetContext context, IEnumerable<IAccountKind> kinds)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(kinds);

        _context = context;
        _kinds = kinds.ToArray();
    }

    public async IAsyncEnumerable<AccountDetails> GetAccountsAsync(
        Guid userId,
        DateOnly on,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        // Договоры и данные видов читаются до счетов: соединение не выполняет второй запрос, пока не прочитан первый.
        List<Func<AccountDetails, AccountDetails>> extensions = [];
        foreach (IAccountKind kind in _kinds)
        {
            extensions.Add(await kind.LoadAsync(userId, on, cancellationToken).ConfigureAwait(false));
        }

        Dictionary<Guid, string[]> contracts = await LoadContractsAsync(userId, cancellationToken).ConfigureAwait(false);
        IQueryable<OperationEntity> operations = GetOperations(userId).Where(operation => operation.Date <= on);

        IAsyncEnumerable<AccountDetails> accounts = GetAccounts(userId)
            .OrderBy(account => account.CreatedAtUtc)
            .ThenBy(account => account.Id)
            .Select(account => new AccountDetails(
                account.Id,
                account.Name,
                account.OpeningBalance,
                account.OpeningBalance
                    + operations
                        .Where(operation => operation.AccountId == account.Id)
                        .Sum(operation => operation.Kind == OperationKind.Income ? operation.Amount : -operation.Amount)
                    + operations
                        .Where(operation => operation.TargetAccountId == account.Id)
                        .Sum(operation => operation.Amount),
                account.Bank,
                account.BankAccountDigits,
                account.IsClosed))
            .AsAsyncEnumerable();
        await foreach (AccountDetails account in accounts.WithCancellation(cancellationToken).ConfigureAwait(false))
        {
            yield return extensions.Aggregate(
                account with { ContractNumbers = contracts.GetValueOrDefault(account.Id) },
                (details, extend) => extend(details));
        }
    }

    public async IAsyncEnumerable<CategoryDetails> GetCategoriesAsync(Guid userId, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        IAsyncEnumerable<CategoryDetails> categories = _context.Categories
            .AsNoTracking()
            .Where(category => category.UserId == userId)
            .OrderBy(category => category.Name)
            .Select(category => new CategoryDetails(category.Id, category.Kind, category.Name))
            .AsAsyncEnumerable();
        await foreach (CategoryDetails category in categories.WithCancellation(cancellationToken).ConfigureAwait(false))
        {
            yield return category;
        }
    }

    public async IAsyncEnumerable<MccDetails> GetMccsAsync([EnumeratorCancellation] CancellationToken cancellationToken)
    {
        IAsyncEnumerable<MccDetails> mccs = _context.Mccs
            .AsNoTracking()
            .OrderBy(mcc => mcc.Code)
            .Select(mcc => new MccDetails(mcc.Code, mcc.Name, mcc.EnglishName))
            .AsAsyncEnumerable();
        await foreach (MccDetails mcc in mccs.WithCancellation(cancellationToken).ConfigureAwait(false))
        {
            yield return mcc;
        }
    }

    // Категория последней операции с этим кодом: так пользователь отметил такую точку в прошлый раз.
    public Task<CategoryDetails?> FindCategoryByMccAsync(Guid userId, OperationKind kind, string mcc, CancellationToken cancellationToken)
    {
        return GetOperations(userId)
            .Where(operation => operation.Kind == kind && operation.Mcc == mcc && operation.CategoryId != null)
            .OrderByDescending(operation => operation.Date)
            .ThenByDescending(operation => operation.CreatedAtUtc)
            .ThenByDescending(operation => operation.Id)
            .Select(operation => new CategoryDetails(operation.Category!.Id, operation.Category.Kind, operation.Category.Name))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async IAsyncEnumerable<OperationDetails> GetOperationsAsync(
        Guid userId,
        DateOnly from,
        DateOnly to,
        int limit,
        bool oldestFirst,
        Guid? accountId,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        // Данные видов читаются до операций: соединение не выполняет второй запрос, пока не прочитан первый.
        Func<OperationDetails, OperationDetails> extend = await LoadOperationsAsync(userId, cancellationToken).ConfigureAwait(false);
        IQueryable<OperationEntity> operations = (accountId is null ? GetOperations(userId) : GetOperations(userId, accountId.Value))
            .Where(operation => operation.Date >= from && operation.Date <= to);

        // У операций из одной выписки время создания общее, а Id растёт в порядке выписки.
        operations = oldestFirst
            ? operations
                .OrderBy(operation => operation.Date)
                .ThenBy(operation => operation.CreatedAtUtc)
                .ThenBy(operation => operation.Id)
            : operations
                .OrderByDescending(operation => operation.Date)
                .ThenByDescending(operation => operation.CreatedAtUtc)
                .ThenByDescending(operation => operation.Id);

        IAsyncEnumerable<OperationDetails> details = operations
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
            .AsAsyncEnumerable();
        await foreach (OperationDetails operation in details.WithCancellation(cancellationToken).ConfigureAwait(false))
        {
            yield return extend(operation);
        }
    }

    // Полученная функция дополняет операцию данными всех видов счетов.
    public async Task<Func<OperationDetails, OperationDetails>> LoadOperationsAsync(Guid userId, CancellationToken cancellationToken)
    {
        List<Func<OperationDetails, OperationDetails>> extensions = [];
        foreach (IAccountKind kind in _kinds)
        {
            extensions.Add(await kind.LoadOperationsAsync(userId, cancellationToken).ConfigureAwait(false));
        }

        return operation => extensions.Aggregate(operation, (details, extend) => extend(details));
    }

    // Названия сравниваются полностью, как и в отчёте по названиям. Для одного счёта считаются только проведённые операции: их можно сделать переводами.
    public async IAsyncEnumerable<SameTitleCount> GetSameTitleCountsAsync(
        Guid userId,
        OperationKind kind,
        string title,
        Guid? exceptId,
        Guid? accountId,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        string trimmedTitle = title.Trim();
        IAsyncEnumerable<SameTitleCount> counts = GetOperations(userId)
            .Where(operation => operation.Kind == kind
                && operation.Title == trimmedTitle
                && operation.ExternalAccountNumber == null
                && !operation.IsTrade
                && operation.Id != exceptId
                && (accountId == null || (operation.AccountId == accountId && !operation.IsPending)))
            .GroupBy(operation => (string?)operation.Category!.Name)
            .Select(group => new SameTitleCount(group.Key, group.Count()))
            .AsAsyncEnumerable();
        await foreach (SameTitleCount count in counts.WithCancellation(cancellationToken).ConfigureAwait(false))
        {
            yield return count;
        }
    }

    public async Task<FlowReport> GetFlowAsync(Guid userId, DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        // Массив нужен: из одних и тех же сумм складываются все группировки отчёта.
        OperationTotal[] totals = await GetTotals(GetOperations(userId).Where(operation => operation.Date >= from && operation.Date <= to))
            .ToArrayAsync(cancellationToken)
            .ConfigureAwait(false);

        DateOnly? firstOperationOn = await GetOperations(userId)
            .MinAsync(operation => (DateOnly?)operation.Date, cancellationToken)
            .ConfigureAwait(false);

        List<AccountKindFlow> kinds = [];
        foreach (IAccountKind kind in _kinds)
        {
            kinds.Add(await kind.GetFlowAsync(userId, from, to, cancellationToken).ConfigureAwait(false));
        }

        // Такие деньги меняют остатки, но доходами и расходами не считаются.
        IQueryable<OperationEntity> operations = GetOperations(userId).Where(operation => operation.Date >= from && operation.Date <= to);
        kinds.Add(await SumFlowAsync(
            AccountKinds.EXTERNAL,
            operations.Where(operation => operation.ExternalAccountNumber != null),
            cancellationToken).ConfigureAwait(false));
        kinds.Add(await SumFlowAsync(AccountKinds.TRADES, operations.Where(operation => operation.IsTrade), cancellationToken).ConfigureAwait(false));

        (decimal profit, decimal loss) = await GetProfitsAsync(userId, from, to, null, cancellationToken).ConfigureAwait(false);
        DateOnly before = from == DateOnly.MinValue ? from : from.AddDays(-1);

        return new FlowReport(
            SelectCategoryTotals(totals, OperationKind.Income),
            SelectCategoryTotals(totals, OperationKind.Expense),
            SelectMccTotals(totals, OperationKind.Income),
            SelectMccTotals(totals, OperationKind.Expense),
            SelectTitleTotals(totals, OperationKind.Income),
            SelectTitleTotals(totals, OperationKind.Expense),
            kinds.Where(flow => flow.In > 0 || flow.Out > 0).ToArray(),
            await GetTotalBalanceAsync(userId, to, cancellationToken).ConfigureAwait(false),
            firstOperationOn,
            await GetTotalBalanceAsync(userId, before, cancellationToken).ConfigureAwait(false),
            profit,
            loss);
    }

    public async IAsyncEnumerable<DailyBalance> GetDailyBalancesAsync(
        Guid userId,
        DateOnly from,
        DateOnly to,
        Guid? accountId,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        decimal balance = accountId is null
            ? await GetMoneyAsync(userId, from, cancellationToken).ConfigureAwait(false)
            : await GetAccountBalanceAsync(userId, accountId.Value, from, cancellationToken).ConfigureAwait(false) ?? 0;

        IAsyncEnumerable<BalanceChange> changes = accountId is null
            ? BalanceChange.SumByDay(GetChanges(userId).Where(change => change.Date > from && change.Date <= to)).AsAsyncEnumerable()
            : GetAccountChangesAsync(userId, accountId.Value, from, to, cancellationToken);

        decimal[] additions = accountId is null
            ? await GetAdditionsAsync(
                userId,
                Enumerable.Range(from.DayNumber, to.DayNumber - from.DayNumber + 1).Select(DateOnly.FromDayNumber).ToArray(),
                cancellationToken).ConfigureAwait(false)
            : new decimal[to.DayNumber - from.DayNumber + 1];

        // Дни без операций в запрос не попадают, их остаток равен предыдущему.
        int day = from.DayNumber;
        await foreach (BalanceChange change in changes.WithCancellation(cancellationToken).ConfigureAwait(false))
        {
            for (; day < change.Date.DayNumber; day++)
            {
                yield return new DailyBalance(DateOnly.FromDayNumber(day), balance + additions[day - from.DayNumber]);
            }

            balance += change.Amount;
        }

        for (; day <= to.DayNumber; day++)
        {
            yield return new DailyBalance(DateOnly.FromDayNumber(day), balance + additions[day - from.DayNumber]);
        }
    }

    // Возвращает null, если счёта у пользователя нет.
    public async Task<AccountReport?> GetAccountReportAsync(
        Guid userId,
        Guid accountId,
        DateOnly from,
        DateOnly to,
        CancellationToken cancellationToken)
    {
        decimal? closingBalance = await GetAccountBalanceAsync(userId, accountId, to, cancellationToken).ConfigureAwait(false);
        if (closingBalance is null)
        {
            return null;
        }

        IQueryable<OperationEntity> operations = GetOperations(userId, accountId)
            .Where(operation => operation.Date >= from && operation.Date <= to);

        OperationTotal[] totals = await GetTotals(operations).ToArrayAsync(cancellationToken).ConfigureAwait(false);

        // Перевод на счёт, от которого известен только номер, записан расходом, а с него — доходом.
        IQueryable<OperationEntity> transfers = operations
            .Where(operation => operation.Kind == OperationKind.Transfer || operation.ExternalAccountNumber != null);
        decimal transfersIn = await transfers
            .Where(operation => operation.TargetAccountId == accountId || operation.Kind == OperationKind.Income)
            .SumAsync(operation => operation.Amount, cancellationToken)
            .ConfigureAwait(false);
        decimal transfersOut = await transfers
            .Where(operation => operation.AccountId == accountId && operation.Kind != OperationKind.Income)
            .SumAsync(operation => operation.Amount, cancellationToken)
            .ConfigureAwait(false);

        decimal trades = await operations
            .Where(operation => operation.IsTrade)
            .SumAsync(operation => operation.Kind == OperationKind.Income ? operation.Amount : -operation.Amount, cancellationToken)
            .ConfigureAwait(false);

        decimal kindChange = await GetKindChangesAsync(userId, accountId, cancellationToken)
            .Where(change => change.Date >= from && change.Date <= to)
            .Select(change => change.Amount)
            .SumAsync(cancellationToken)
            .ConfigureAwait(false);

        decimal change = totals.Sum(total => total.Kind == OperationKind.Income ? total.Amount : -total.Amount)
            + transfersIn
            - transfersOut
            + trades
            + kindChange;

        (decimal profit, decimal loss) = await GetProfitsAsync(userId, from, to, accountId, cancellationToken).ConfigureAwait(false);

        return new AccountReport(
            closingBalance.Value - change,
            closingBalance.Value,
            SelectCategoryTotals(totals, OperationKind.Income),
            SelectCategoryTotals(totals, OperationKind.Expense),
            SelectMccTotals(totals, OperationKind.Income),
            SelectMccTotals(totals, OperationKind.Expense),
            SelectTitleTotals(totals, OperationKind.Income),
            SelectTitleTotals(totals, OperationKind.Expense),
            transfersIn,
            transfersOut,
            await GetFirstDayAsync(userId, accountId, cancellationToken).ConfigureAwait(false),
            profit,
            loss);
    }

    // Возвращает день, когда на счёте впервые что-то произошло: операция либо событие, известное только виду счёта.
    public async Task<DateOnly?> GetFirstDayAsync(Guid userId, Guid accountId, CancellationToken cancellationToken)
    {
        DateOnly? firstOperationOn = await GetOperations(userId, accountId)
            .MinAsync(operation => (DateOnly?)operation.Date, cancellationToken)
            .ConfigureAwait(false);

        return await GetKindChangesAsync(userId, accountId, cancellationToken)
            .Select(change => (DateOnly?)change.Date)
            .Append(firstOperationOn)
            .MinAsync(cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }

    private static async Task<AccountKindFlow> SumFlowAsync(string kind, IQueryable<OperationEntity> operations, CancellationToken cancellationToken)
    {
        Dictionary<OperationKind, decimal> sums = await operations
            .GroupBy(operation => operation.Kind)
            .Select(group => new { Kind = group.Key, Amount = group.Sum(operation => operation.Amount) })
            .ToDictionaryAsync(group => group.Kind, group => group.Amount, cancellationToken)
            .ConfigureAwait(false);

        return new AccountKindFlow(
            kind,
            sums.GetValueOrDefault(OperationKind.Income),
            sums.GetValueOrDefault(OperationKind.Expense));
    }

    // Возвращает null, если счёта у пользователя нет.
    public async Task<decimal?> GetAccountBalanceAsync(Guid userId, Guid accountId, DateOnly on, CancellationToken cancellationToken)
    {
        decimal? opening = await GetAccounts(userId)
            .Where(account => account.Id == accountId)
            .Select(account => (decimal?)account.OpeningBalance)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        decimal change = await BalanceChange.Select(GetOperations(userId), accountId)
            .Where(change => change.Date <= on)
            .SumAsync(change => change.Amount, cancellationToken)
            .ConfigureAwait(false);

        decimal kindChange = await GetKindChangesAsync(userId, accountId, cancellationToken)
            .Where(change => change.Date <= on)
            .Select(change => change.Amount)
            .SumAsync(cancellationToken)
            .ConfigureAwait(false);

        return opening + change + kindChange;
    }

    // Возвращает то, что меняет остаток счёта помимо операций.
    private IAsyncEnumerable<BalanceChange> GetKindChangesAsync(Guid userId, Guid accountId, CancellationToken cancellationToken)
    {
        return _kinds.ToAsyncEnumerable().SelectMany(kind => kind.GetChangesAsync(userId, accountId, cancellationToken));
    }

    // Складывает отдельно прибыли и убытки: первые — доход, вторые — расход.
    private async Task<(decimal Profit, decimal Loss)> GetProfitsAsync(
        Guid userId,
        DateOnly from,
        DateOnly to,
        Guid? accountId,
        CancellationToken cancellationToken)
    {
        decimal profits = 0;
        decimal losses = 0;
        IAsyncEnumerable<decimal> results = _kinds.ToAsyncEnumerable()
            .SelectMany(kind => kind.GetProfitsAsync(userId, from, to, accountId, cancellationToken));
        await foreach (decimal result in results.WithCancellation(cancellationToken).ConfigureAwait(false))
        {
            profits += Math.Max(0, result);
            losses += Math.Max(0, -result);
        }

        return (profits, losses);
    }

    /*
     * Общий остаток меняют доходы и расходы своих счетов и переводы между своим и остальными: погашение кредита
     * уменьшает свои деньги. Перевод между двумя своими счетами его не меняет.
     */
    private IQueryable<BalanceChange> GetChanges(Guid userId)
    {
        IQueryable<Guid> ownIds = GetOwnAccounts(userId).Select(account => account.Id);

        return GetOperations(userId)
            .Select(operation => new
            {
                operation.Date,
                operation.Amount,
                operation.Kind,
                IsFromOwn = ownIds.Contains(operation.AccountId),
                IsToOwn = operation.TargetAccountId != null && ownIds.Contains(operation.TargetAccountId.Value),
            })
            .Where(operation => operation.IsFromOwn != operation.IsToOwn)
            .Select(operation => new BalanceChange()
            {
                Date = operation.Date,
                Amount = operation.Kind == OperationKind.Income || operation.IsToOwn ? operation.Amount : -operation.Amount,
            });
    }

    private async Task<decimal> GetTotalBalanceAsync(Guid userId, DateOnly on, CancellationToken cancellationToken)
    {
        decimal[] additions = await GetAdditionsAsync(userId, [on], cancellationToken).ConfigureAwait(false);

        return additions[0] + await GetMoneyAsync(userId, on, cancellationToken).ConfigureAwait(false);
    }

    // Складывает то, чем виды счетов дополняют общий остаток в каждый из дней. Массив нужен: сумма дня готова, только когда прочитан последний вид.
    private async Task<decimal[]> GetAdditionsAsync(Guid userId, DateOnly[] days, CancellationToken cancellationToken)
    {
        decimal[] sums = new decimal[days.Length];
        foreach (IAccountKind kind in _kinds)
        {
            int day = 0;
            await foreach (decimal addition in kind.GetAdditionsAsync(userId, days, cancellationToken).ConfigureAwait(false))
            {
                sums[day] += addition;
                day++;
            }
        }

        return sums;
    }

    // Начальные остатки своих счетов и все операции по указанный день.
    private async Task<decimal> GetMoneyAsync(Guid userId, DateOnly on, CancellationToken cancellationToken)
    {
        decimal opening = await GetOwnAccounts(userId)
            .SumAsync(account => account.OpeningBalance, cancellationToken)
            .ConfigureAwait(false);

        decimal change = await GetChanges(userId)
            .Where(change => change.Date <= on)
            .SumAsync(change => change.Amount, cancellationToken)
            .ConfigureAwait(false);

        return opening + change;
    }

    private async Task<Dictionary<Guid, string[]>> LoadContractsAsync(Guid userId, CancellationToken cancellationToken)
    {
        ContractAccountEntity[] contracts = await _context.ContractAccounts
            .AsNoTracking()
            .Where(contract => contract.UserId == userId)
            .OrderBy(contract => contract.ContractNumber)
            .ToArrayAsync(cancellationToken)
            .ConfigureAwait(false);

        return contracts
            .GroupBy(contract => contract.AccountId, contract => contract.ContractNumber)
            .ToDictionary(numbers => numbers.Key, numbers => numbers.ToArray());
    }

    private IQueryable<AccountEntity> GetOwnAccounts(Guid userId)
    {
        return _kinds.Aggregate(GetAccounts(userId), (accounts, kind) => kind.SelectOwnMoney(accounts));
    }

    private IQueryable<AccountEntity> GetAccounts(Guid userId)
    {
        return _context.Accounts.AsNoTracking().Where(account => account.UserId == userId);
    }

    private IQueryable<OperationEntity> GetOperations(Guid userId)
    {
        return _context.Operations.AsNoTracking().Where(operation => operation.UserId == userId);
    }

    private IQueryable<OperationEntity> GetOperations(Guid userId, Guid accountId)
    {
        return GetOperations(userId).Where(operation => operation.AccountId == accountId || operation.TargetAccountId == accountId);
    }

    // Возвращает изменения остатка одного счёта после первого дня и по последний, по одному на день. Наборы читаются по очереди.
    private IAsyncEnumerable<BalanceChange> GetAccountChangesAsync(
        Guid userId,
        Guid accountId,
        DateOnly after,
        DateOnly to,
        CancellationToken cancellationToken)
    {
        return BalanceChange
            .SumByDay(BalanceChange.Select(GetOperations(userId), accountId))
            .AsAsyncEnumerable()
            .Concat(GetKindChangesAsync(userId, accountId, cancellationToken))
            .Where(change => change.Date > after && change.Date <= to)
            .GroupBy(change => change.Date)
            .OrderBy(day => day.Key)
            .Select(day => new BalanceChange() { Date = day.Key, Amount = day.Sum(change => change.Amount) });
    }

    // Доходы и расходы сложены сразу по всем признакам: из этих сумм складывается любая группировка.
    private static IQueryable<OperationTotal> GetTotals(IQueryable<OperationEntity> operations)
    {
        return operations
            .Where(operation => operation.Kind != OperationKind.Transfer && operation.ExternalAccountNumber == null && !operation.IsTrade)
            .GroupBy(operation => new { operation.Kind, Category = (string?)operation.Category!.Name, operation.Mcc, operation.Title })
            .Select(group => new OperationTotal()
            {
                Kind = group.Key.Kind,
                Category = group.Key.Category,
                Mcc = group.Key.Mcc,
                Title = group.Key.Title,
                Amount = group.Sum(operation => operation.Amount),
            });
    }

    private static CategoryTotal[] SelectCategoryTotals(OperationTotal[] totals, OperationKind kind)
    {
        return totals
            .Where(total => total.Kind == kind)
            .GroupBy(total => total.Category)
            .Select(group => new CategoryTotal(group.Key, group.Sum(total => total.Amount)))
            .OrderByDescending(total => total.Amount)
            .ToArray();
    }

    private static MccTotal[] SelectMccTotals(OperationTotal[] totals, OperationKind kind)
    {
        return totals
            .Where(total => total.Kind == kind)
            .GroupBy(total => total.Mcc)
            .Select(group => new MccTotal(group.Key, group.Sum(total => total.Amount)))
            .OrderByDescending(total => total.Amount)
            .ToArray();
    }

    private static TitleTotal[] SelectTitleTotals(OperationTotal[] totals, OperationKind kind)
    {
        return totals
            .Where(total => total.Kind == kind)
            .GroupBy(total => total.Title)
            .Select(group => new TitleTotal(group.Key, group.Sum(total => total.Amount), group.All(total => total.Mcc is not null)))
            .OrderByDescending(total => total.Amount)
            .ToArray();
    }
}
