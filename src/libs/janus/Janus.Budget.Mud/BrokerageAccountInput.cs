using Janus.Budget.Contracts;
using Janus.Budget.Mud.Resources;

namespace Janus.Budget.Mud;

/// <summary>
/// Брокерский счёт. В поле суммы пользователь вводит деньги, которые не вложены в бумаги.
/// </summary>
public sealed class BrokerageAccountInput : AccountKindInput
{
    internal override string? Kind => AccountKinds.BROKERAGE;

    internal override string NameLabel => BudgetMudTexts.KIND_BROKERAGE;

    internal override string SuggestedName => BudgetMudTexts.NAME_BROKERAGE;

    internal override string AmountLabel => BudgetMudTexts.FIELD_FREE_MONEY;

    internal override string AmountHint => BudgetMudTexts.FREE_MONEY_HINT;

    internal override string NewImportHint => BudgetMudTexts.IMPORT_FREE_MONEY_NEW;

    internal override string ExistingImportHint => BudgetMudTexts.IMPORT_FREE_MONEY_EXISTING;

    internal override string NewImportError => BudgetMudTexts.IMPORT_FREE_MONEY_ERROR;

    internal override string AmountNeeded => BudgetMudTexts.IMPORT_STATUS_FREE_MONEY;

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="BrokerageAccountInput"/>.
    /// </summary>
    public BrokerageAccountInput() : base()
    {
    }

    /// <inheritdoc/>
    public override SaveAccountRequest CreateRequest(decimal balance, DateOnly today)
    {
        return new SaveBrokerageAccountRequest();
    }
}