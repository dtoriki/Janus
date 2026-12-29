using Janus.Budget.Contracts;
using Janus.Budget.Mud.Resources;
using Microsoft.AspNetCore.Components;

namespace Janus.Budget.Mud.Components;

/// <summary>
/// Список операций. Сначала показаны шесть, остальные открываются частями. Полный список показан сразу.
/// </summary>
public partial class OperationList : BudgetComponentBase
{
    private const int FIRST_COUNT = 6;
    private const int PAGE_SIZE = 20;

    private int _addedCount;

    private int VisibleCount => IsFull ? Operations.Count : FIRST_COUNT + _addedCount;

    /// <summary>
    /// Возвращает или задаёт операции в порядке показа.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public IReadOnlyList<OperationDetails> Operations { get; set; } = [];

    /// <summary>
    /// Возвращает или задаёт счета, чьи названия выводятся рядом с операциями.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public IReadOnlyList<AccountDetails> Accounts { get; set; } = [];

    /// <summary>
    /// Возвращает или задаёт справочник MCC, чьи названия выводятся рядом с операциями.
    /// </summary>
    [Parameter]
    public IReadOnlyList<MccDetails> Mccs { get; set; } = [];

    /// <summary>
    /// Возвращает или задаёт сегодняшний день пользователя.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public DateOnly Today { get; set; }

    /// <summary>
    /// Возвращает или задаёт счёт, для которого показаны операции: у переводов виден знак изменения его остатка.
    /// </summary>
    [Parameter]
    public Guid? AccountId { get; set; }

    /// <summary>
    /// Возвращает или задаёт текст, который заменяет пустой список.
    /// </summary>
    [Parameter]
    public string? EmptyText { get; set; }

    /// <summary>
    /// Возвращает или задаёт признак полного списка: все операции показаны сразу, у операций с названием видна категория.
    /// </summary>
    [Parameter]
    public bool IsFull { get; set; }

    /// <summary>
    /// Возвращает или задаёт обработчик нажатия на операцию.
    /// </summary>
    [Parameter]
    public EventCallback<OperationDetails> OnSelect { get; set; }

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="OperationList"/>.
    /// </summary>
    public OperationList()
    {
    }

    // Без названия операция и так подписана категорией.
    private string? GetCategory(OperationDetails operation)
    {
        return IsFull && operation.Title is not null && operation.Category is not null ? $" · {operation.Category}" : null;
    }

    // Если перевод больше долга, рядом указана погашенная часть.
    private string? GetRepayment(OperationDetails operation)
    {
        string? repaid = operation.Repaid < operation.Amount ? $" {MoneyText.Format(operation.Repaid)}" : null;

        return RepaymentAccounts.IsRepayment(operation, Accounts) ? $" · {Localizer[BudgetMudTexts.REPAYMENT]}{repaid}" : null;
    }

    private string GetAccounts(OperationDetails operation)
    {
        string account = GetAccount(operation.AccountId);

        if (operation.ExternalAccountNumber is not null)
        {
            string number = BudgetLabels.GetNumber(Mask.Show(operation, nameof(operation.ExternalAccountNumber))!);

            return operation.Kind == OperationKind.Income ? $"{number} → {account}" : $"{account} → {number}";
        }

        return operation.TargetAccountId is null ? account : $"{account} → {GetAccount(operation.TargetAccountId.Value)}";
    }

    private string GetAccount(Guid id)
    {
        return Accounts.FirstOrDefault(account => account.Id == id) is { } found ? Mask.Show(found, nameof(found.Name))! : string.Empty;
    }

    private string GetAmount(OperationDetails operation)
    {
        if (AccountId is not null)
        {
            return MoneyText.FormatChange(AccountOperations.GetChange(operation, AccountId.Value));
        }

        return operation.Kind switch
        {
            OperationKind.Income => MoneyText.FormatChange(operation.Amount),
            OperationKind.Expense => MoneyText.FormatChange(-operation.Amount),
            _ => MoneyText.Format(operation.Amount),
        };
    }
}
