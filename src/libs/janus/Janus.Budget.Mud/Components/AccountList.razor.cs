using Dtoriki.Blazor.Localization;
using Janus.Budget.Contracts;
using Janus.Budget.Mud.Resources;
using Microsoft.AspNetCore.Components;

namespace Janus.Budget.Mud.Components;

/// <summary>
/// Список счетов с остатками, кнопки нового счёта и загрузки выписки.
/// </summary>
/// <remarks>
/// Если среди счетов есть такие, где деньги не свои, счета разделены на группы по видам. Долг по кредитным счетам показан отдельно и без минуса.
/// </remarks>
public partial class AccountList : LocalizedComponentBase<BudgetMudTexts>
{
    // Закрытые счета без денег и долга на группы не делятся: суммы у них нулевые.
    private bool HasGroups => Accounts.Any(account =>
        BudgetLabels.GetAccountGroup(account) != BudgetMudTexts.ACCOUNTS_OWN && (!account.IsClosed || account.TotalValue != 0));

    /// <summary>
    /// Возвращает или задаёт счета.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public IReadOnlyList<AccountDetails> Accounts { get; set; } = [];

    /// <summary>
    /// Возвращает или задаёт сегодняшний день пользователя.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public DateOnly Today { get; set; }

    /// <summary>
    /// Возвращает или задаёт текст, который заменяет пустой список.
    /// </summary>
    [Parameter]
    public string? EmptyText { get; set; }

    /// <summary>
    /// Возвращает или задаёт обработчик нажатия на счёт.
    /// </summary>
    [Parameter]
    public EventCallback<AccountDetails> OnSelect { get; set; }

    /// <summary>
    /// Возвращает или задаёт обработчик нажатия на кнопку нового счёта. Без него кнопки нет.
    /// </summary>
    [Parameter]
    public EventCallback OnCreate { get; set; }

    /// <summary>
    /// Возвращает или задаёт обработчик нажатия на кнопку загрузки выписки. Без него кнопки нет.
    /// </summary>
    [Parameter]
    public EventCallback OnImport { get; set; }

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="AccountList"/>.
    /// </summary>
    public AccountList()
    {
    }

    // Первыми идут обычные счета, за ними остальные со своими деньгами, последними — те, где деньги банка.
    private IEnumerable<IGrouping<string, AccountDetails>> GetGroups()
    {
        return Accounts
            .GroupBy(BudgetLabels.GetAccountGroup)
            .OrderByDescending(accounts => accounts.Key == BudgetMudTexts.ACCOUNTS_OWN)
            .ThenByDescending(accounts => accounts.First().IsOwnMoney);
    }
}
