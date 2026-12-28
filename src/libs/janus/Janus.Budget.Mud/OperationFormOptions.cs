using Janus.Budget.Contracts;

namespace Janus.Budget.Mud;

/// <summary>
/// Данные и действия формы операции.
/// </summary>
public sealed class OperationFormOptions
{
    /// <summary>
    /// Возвращает или инициализирует счета пользователя, хотя бы один.
    /// </summary>
    public required IReadOnlyList<AccountDetails> Accounts { get; init; }

    /// <summary>
    /// Возвращает или инициализирует категории пользователя. В поле категории можно вписать и ту, которой здесь нет.
    /// </summary>
    public required IReadOnlyList<CategoryDetails> Categories { get; init; }

    /// <summary>
    /// Возвращает или инициализирует справочник MCC. В поле можно ввести и код, которого здесь нет.
    /// </summary>
    public IReadOnlyList<MccDetails> Mccs { get; init; } = [];

    /// <summary>
    /// Возвращает или инициализирует изменяемую операцию либо <see langword="null"/> для новой.
    /// </summary>
    public OperationDetails? Operation { get; init; }

    /// <summary>
    /// Возвращает или инициализирует счёт, выбранный в новой операции. По умолчанию выбран первый из <see cref="Accounts"/>.
    /// </summary>
    public Guid? AccountId { get; init; }

    /// <summary>
    /// Возвращает или инициализирует кредитный счёт, который пользователь раньше указал для договора этой операции.
    /// Он предлагается, когда операцию называют погашением.
    /// </summary>
    public Guid? ContractAccountId { get; init; }

    /// <summary>
    /// Возвращает или инициализирует сегодняшний день пользователя.
    /// </summary>
    public required DateOnly Today { get; init; }

    /// <summary>
    /// Возвращает или инициализирует поиск категории по виду операции и коду MCC. Он возвращает название либо <see langword="null"/>, если подходящей нет.
    /// Если поиск не задан, код не влияет на категорию.
    /// </summary>
    public Func<OperationKind, string, Task<string?>>? OnFindCategory { get; init; }

    /// <summary>
    /// Возвращает или инициализирует подсчёт остальных операций с тем же видом и названием по категориям.
    /// Если подсчёт не задан, поставить категорию всем таким операциям окно не предлагает.
    /// </summary>
    public Func<OperationKind, string, Task<IReadOnlyList<SameTitleCount>>>? OnCountSameTitle { get; init; }

    /// <summary>
    /// Возвращает или инициализирует подсчёт остальных операций, у которых счёт, вид и название такие же, как у <see cref="Operation"/>.
    /// Если подсчёт не задан, сделать переводами и их окно не предлагает.
    /// </summary>
    public Func<Task<int>>? OnCountSameTransfers { get; init; }

    /// <summary>
    /// Возвращает или инициализирует сохранение операции. Оно возвращает причину отказа либо <see langword="null"/> при успехе.
    /// </summary>
    public required Func<SaveOperationRequest, Task<string?>> OnSave { get; init; }

    /// <summary>
    /// Возвращает или инициализирует удаление операции. Оно возвращает причину отказа либо <see langword="null"/> при успехе.
    /// Если удаление не задано, кнопки удаления нет.
    /// </summary>
    public Func<Task<string?>>? OnDelete { get; init; }

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="OperationFormOptions"/>.
    /// </summary>
    public OperationFormOptions()
    {
    }
}
