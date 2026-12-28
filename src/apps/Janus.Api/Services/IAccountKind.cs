using Janus.Budget.Contracts;
using Janus.Budget.Data.Entities;

namespace Janus.Api.Services;

/*
 * Вид счёта, у которого есть свои данные сверх общих. BudgetReader и BudgetWriter отдельных видов не знают:
 * новому виду нужны своя таблица, наследники AccountDetails и SaveAccountRequest и реализация этого интерфейса.
 */
internal interface IAccountKind
{
    // Убирает счета этого вида, если деньги на них не входят в общий остаток.
    IQueryable<AccountEntity> SelectOwnMoney(IQueryable<AccountEntity> accounts);

    // Читает данные вида на указанный день. Полученная функция дополняет ими счёт своего вида, а остальные возвращает прежними.
    Task<Func<AccountDetails, AccountDetails>> LoadAsync(Guid userId, DateOnly on, CancellationToken cancellationToken);

    // Складывает деньги, которые за период пришли со счетов этого вида и ушли на них. Доходами и расходами они не считаются.
    Task<AccountKindFlow> GetFlowAsync(Guid userId, DateOnly from, DateOnly to, CancellationToken cancellationToken);

    // Возвращает ключ текста с причиной отказа. Для запроса другого вида возвращает null.
    string? Validate(SaveAccountRequest request);

    // Записывает данные вида в контекст, а если счёт теперь другого вида, удаляет их.
    Task ApplyAsync(Guid accountId, SaveAccountRequest request, CancellationToken cancellationToken);
}
