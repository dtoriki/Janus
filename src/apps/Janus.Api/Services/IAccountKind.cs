using Janus.Budget.Contracts;
using Janus.Budget.Data.Entities;

namespace Janus.Api.Services;

/*
 * Вид счёта, у которого есть свои данные сверх общих. BudgetReader и BudgetWriter отдельных видов не знают:
 * новому виду нужны своя таблица, наследники AccountDetails и SaveAccountRequest и реализация этого интерфейса.
 * Пока набор читается, других запросов к базе делать нельзя: соединение не выполняет второй запрос, пока не прочитан первый.
 */
internal interface IAccountKind
{
    // Убирает счета этого вида, если деньги на них не входят в общий остаток.
    IQueryable<AccountEntity> SelectOwnMoney(IQueryable<AccountEntity> accounts)
    {
        return accounts;
    }

    // Складывает то, чем счета этого вида дополняют общий остаток сверх начальных остатков и операций, в конце каждого дня. Дни идут по возрастанию.
    IAsyncEnumerable<decimal> GetAdditionsAsync(Guid userId, IReadOnlyList<DateOnly> days, CancellationToken cancellationToken)
    {
        return AsyncEnumerable.Repeat(0m, days.Count);
    }

    // Читает данные вида на указанный день. Полученная функция дополняет ими счёт своего вида, а остальные возвращает прежними.
    Task<Func<AccountDetails, AccountDetails>> LoadAsync(Guid userId, DateOnly on, CancellationToken cancellationToken);

    // Полученная функция дополняет данными вида операции, которые его касаются, а остальные возвращает прежними.
    Task<Func<OperationDetails, OperationDetails>> LoadOperationsAsync(Guid userId, CancellationToken cancellationToken)
    {
        return Task.FromResult<Func<OperationDetails, OperationDetails>>(operation => operation);
    }

    // Складывает деньги, которые за период пришли со счетов этого вида и ушли на них. Доходами и расходами они не считаются.
    Task<AccountKindFlow> GetFlowAsync(Guid userId, DateOnly from, DateOnly to, CancellationToken cancellationToken);

    // Возвращает доходы и убытки за период, которых нет среди операций: прибыль от каждой продажи, у убыточной она меньше нуля.
    IAsyncEnumerable<decimal> GetProfitsAsync(Guid userId, DateOnly from, DateOnly to, Guid? accountId, CancellationToken cancellationToken)
    {
        return AsyncEnumerable.Empty<decimal>();
    }

    // Возвращает ключ текста с причиной отказа. Для запроса другого вида возвращает null.
    string? Validate(SaveAccountRequest request);

    // Проверяет, что счёт можно изменить так, как указано в запросе. Возвращает ключ текста с причиной отказа либо null.
    Task<string?> ValidateChangeAsync(Guid userId, Guid accountId, SaveAccountRequest request, CancellationToken cancellationToken)
    {
        return Task.FromResult<string?>(null);
    }

    // Складывает по дням то, что меняет остаток счёта помимо операций. Дни, когда остаток не изменился, но на счёте что-то произошло, входят с нулём.
    IAsyncEnumerable<BalanceChange> GetChangesAsync(Guid userId, Guid accountId, CancellationToken cancellationToken)
    {
        return AsyncEnumerable.Empty<BalanceChange>();
    }

    // Проверяет, есть ли на счёте что-то ценное, кроме денег: такой счёт не закрывается.
    Task<bool> HasAssetsAsync(Guid accountId, CancellationToken cancellationToken)
    {
        return Task.FromResult(false);
    }

    // Проверяет, есть ли у счёта записи, которые пропали бы вместе с ним: такой счёт не удаляется.
    Task<bool> HasRecordsAsync(Guid accountId, CancellationToken cancellationToken)
    {
        return Task.FromResult(false);
    }

    // Записывает данные вида в контекст, а если счёт теперь другого вида, удаляет их.
    Task ApplyAsync(Guid accountId, SaveAccountRequest request, CancellationToken cancellationToken);
}
