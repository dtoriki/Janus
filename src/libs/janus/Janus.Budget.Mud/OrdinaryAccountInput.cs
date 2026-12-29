using Janus.Budget.Contracts;
using Janus.Budget.Mud.Resources;

namespace Janus.Budget.Mud;

/// <summary>
/// Обычный счёт: кроме общих данных у него ничего нет.
/// </summary>
public sealed class OrdinaryAccountInput : AccountKindInput
{
    internal override string NameLabel => BudgetMudTexts.KIND_ORDINARY;

    internal override string SuggestedName => BudgetMudTexts.NAME_CARD;

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="OrdinaryAccountInput"/>.
    /// </summary>
    public OrdinaryAccountInput() : base()
    {
    }

    /// <inheritdoc/>
    public override SaveAccountRequest CreateRequest(decimal balance, DateOnly today)
    {
        return new SaveAccountRequest();
    }
}
