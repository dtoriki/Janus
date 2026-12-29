using System.Globalization;
using Janus.Budget.Contracts;
using Janus.Budget.Mud.Resources;
using Janus.Mud.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using MudBlazor;

namespace Janus.Budget.Mud.Components;

/// <summary>
/// Загрузка выписки Альфа-Банка: выбор файла, счетов и категорий, затем итог.
/// </summary>
public partial class StatementImportForm : BudgetComponentBase
{
    private byte[] _file = [];
    private string? _fileName;
    private StatementPreview? _preview;
    private ImportAccountChoice[] _choices = [];
    private ImportResult? _result;
    private string? _failure;
    private bool _useBankCategories;
    private bool _isChecked;
    private bool _isBusy;
    private int _selectedIndex;
    private JanusDetailList<ImportAccountChoice>? _list;

    // Новое поле вместо прежнего: иначе повторный выбор того же файла браузер не заметит.
    private int _inputKey;

    /// <summary>
    /// Возвращает или задаёт счета пользователя.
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
    /// Возвращает или задаёт чтение выписки. Оно возвращает её содержание либо причину отказа.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public Func<PreviewStatementRequest, Task<(StatementPreview? Preview, string? Failure)>> OnPreview { get; set; } = default!;

    /// <summary>
    /// Возвращает или задаёт загрузку выписки. Она возвращает итог либо причину отказа.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public Func<ImportStatementRequest, Task<(ImportResult? Result, string? Failure)>> OnImport { get; set; } = default!;

    /// <summary>
    /// Возвращает или задаёт обработчик ухода с экрана: после загрузки или при отказе от неё.
    /// </summary>
    [Parameter]
    public EventCallback OnComplete { get; set; }

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="StatementImportForm"/>.
    /// </summary>
    public StatementImportForm()
    {
    }

    private async Task ReadAsync(InputFileChangeEventArgs args)
    {
        IBrowserFile file = args.File;
        Restart();
        _fileName = file.Name;

        if (file.Size > BudgetLimits.STATEMENT_MAX_SIZE)
        {
            _failure = Localizer[BudgetMudTexts.IMPORT_TOO_LARGE];

            return;
        }

        _isBusy = true;

        try
        {
            using MemoryStream content = new();
            await using (Stream stream = file.OpenReadStream(BudgetLimits.STATEMENT_MAX_SIZE))
            {
                await stream.CopyToAsync(content);
            }

            _file = content.ToArray();
            (_preview, _failure) = await OnPreview(new PreviewStatementRequest() { File = _file });
            _choices = _preview is null
                ? []
                :
                [
                    .. _preview.Accounts.Select(account => new ImportAccountChoice(account, Accounts)),
                    .. _preview.Counterparties.Select(account => new ImportAccountChoice(account, Accounts, isCounterparty: true, GetCounterpartyName(account))),
                ];
        }
        catch (IOException)
        {
            _failure = Localizer[BudgetMudTexts.IMPORT_FILE_FAILED];
        }
        finally
        {
            _isBusy = false;
            _inputKey++;
        }
    }

    private async Task ImportAsync()
    {
        _isChecked = true;

        if (_isBusy)
        {
            return;
        }

        int invalidIndex = Array.FindIndex(_choices, choice => choice.IsInvalid);
        if (invalidIndex >= 0)
        {
            // Поля закрытых счетов не видны, поэтому открывается первый счёт с ошибкой.
            _selectedIndex = invalidIndex;
            _list?.FocusSelected();

            return;
        }

        ImportStatementRequest request = new()
        {
            File = _file,
            Today = Today,
            UseBankCategories = _useBankCategories,
            Accounts = _choices
                .Where(choice => !choice.IsSkipped)
                .Select(choice => choice.CreateRequest(Today))
                .ToArray(),
        };
        _isBusy = true;

        try
        {
            (_result, _failure) = await OnImport(request);
        }
        finally
        {
            _isBusy = false;
        }
    }

    private void Restart()
    {
        _file = [];
        _fileName = null;
        _preview = null;
        _choices = [];
        _selectedIndex = 0;
        _result = null;
        _failure = null;
        _isChecked = false;
    }

    private bool IsInvalid(ImportAccountChoice choice)
    {
        return _isChecked && choice.IsInvalid;
    }

    private string? GetSourceName(ImportAccountChoice choice)
    {
        return choice.IsCounterparty ? Localizer[BudgetMudTexts.IMPORT_COUNTERPARTY] : Mask.Show(choice.Source, nameof(choice.Source.Name));
    }

    private string GetSourceNumber(ImportAccountChoice choice)
    {
        return BudgetLabels.GetNumber(Mask.Show(choice.Source, nameof(choice.Source.Number))!);
    }

    // У пропущенного счёта вида нет: он не создаётся.
    private string GetSummary(ImportAccountChoice choice)
    {
        string count = Localizer[choice.IsCounterparty ? BudgetMudTexts.IMPORT_COUNTERPARTY_COUNT : BudgetMudTexts.IMPORT_COUNT, FormatCount(choice.Source.Count)];

        return choice.IsSkipped ? count : $"{Localizer[choice.Kind.NameLabel]} · {count}";
    }

    private string GetTargetName(Guid id, bool isCounterparty)
    {
        if (id == ImportAccountChoice.NewAccount)
        {
            return Localizer[BudgetMudTexts.NEW_ACCOUNT];
        }

        return id == ImportAccountChoice.SkippedAccount
            ? Localizer[isCounterparty ? BudgetMudTexts.IMPORT_KEEP_NUMBER : BudgetMudTexts.IMPORT_SKIP]
            : Accounts.FirstOrDefault(account => account.Id == id) is { } found ? Mask.Show(found, nameof(found.Name))! : string.Empty;
    }

    // Банк назвал только номер, поэтому название подсказывает вид счёта.
    private string? GetCounterpartyName(StatementAccount account)
    {
        return account.Kind == AccountKinds.BROKERAGE ? Localizer[BudgetMudTexts.NAME_BROKERAGE].Value : null;
    }

    private string? GetError(bool isInvalid, string key)
    {
        return _isChecked && isInvalid ? Localizer[key].Value : null;
    }

    private static string GetStatusName(ImportAccountChoice choice)
    {
        return choice switch
        {
            { IsFilled: true } => "filled",
            { IsSkipped: true } => "skipped",
            _ => "needed",
        };
    }

    private static string GetStatusIcon(ImportAccountChoice choice)
    {
        return choice switch
        {
            { IsFilled: true } => Icons.Material.Outlined.CheckCircle,
            { IsSkipped: true } => Icons.Material.Outlined.RemoveCircleOutline,
            _ => Icons.Material.Outlined.ErrorOutline,
        };
    }

    private static string FormatCount(int count)
    {
        return count.ToString("N0", CultureInfo.CurrentCulture);
    }

    private static string FormatDate(DateOnly date)
    {
        return date.ToString("d", CultureInfo.CurrentCulture);
    }
}
