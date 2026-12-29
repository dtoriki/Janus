using Janus.Budget.Contracts;
using Janus.Budget.Mud.Resources;

namespace Janus.Budget.Mud;

/// <summary>
/// Данные вида счёта, которые пользователь вводит в форме сверх общих: названия, суммы и банка.
/// </summary>
public abstract class AccountKindInput
{
    /// <summary>
    /// Возвращает признак того, что введённые данные сохранить нельзя.
    /// </summary>
    public virtual bool IsInvalid => false;

    // Вид из AccountKinds либо null у обычного счёта.
    internal virtual string? Kind => null;

    // Название вида.
    internal abstract string NameLabel { get; }

    // Название, которое подсказано новому счёту.
    internal abstract string SuggestedName { get; }

    // Подпись поля суммы.
    internal virtual string AmountLabel => BudgetMudTexts.FIELD_CURRENT_BALANCE;

    // Пояснение к полю суммы либо null, если подписи достаточно.
    internal virtual string? AmountHint => null;

    // Пояснение к сумме при загрузке выписки нового счёта: в самой выписке её нет.
    internal virtual string NewImportHint => BudgetMudTexts.IMPORT_BALANCE_NEW;

    // То же для существующего счёта: его сумму можно не указывать.
    internal virtual string ExistingImportHint => BudgetMudTexts.IMPORT_BALANCE_EXISTING;

    // Просьба ввести сумму нового счёта.
    internal virtual string NewImportError => BudgetMudTexts.IMPORT_BALANCE_ERROR;

    // Коротко о том, что сумма не введена.
    internal virtual string AmountNeeded => BudgetMudTexts.IMPORT_STATUS_BALANCE;

    // Коротко о том, почему данные вида нельзя сохранить.
    internal virtual string DataNeeded => BudgetMudTexts.IMPORT_STATUS_CHECK;

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="AccountKindInput"/>.
    /// </summary>
    protected AccountKindInput()
    {
    }

    /// <summary>
    /// Переводит введённую сумму в остаток счёта и обратно.
    /// </summary>
    /// <param name="amount">Сумма из поля либо остаток счёта.</param>
    /// <returns>Остаток счёта либо сумма для поля. <see langword="null"/>, если сумма не введена.</returns>
    public virtual decimal? ConvertAmount(decimal? amount)
    {
        return amount;
    }

    /// <summary>
    /// Создаёт запрос с данными вида. Общие данные в нём не заполнены.
    /// </summary>
    /// <param name="balance">Остаток счёта.</param>
    /// <param name="today">Сегодняшний день пользователя.</param>
    /// <returns>Запрос того вида, который выбрал пользователь.</returns>
    public abstract SaveAccountRequest CreateRequest(decimal balance, DateOnly today);
}
