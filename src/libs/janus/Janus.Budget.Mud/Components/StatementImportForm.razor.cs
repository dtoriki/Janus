using System.Globalization;
using Dtoriki.Blazor.Localization;
using Janus.Budget.Contracts;
using Janus.Budget.Mud.Resources;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace Janus.Budget.Mud.Components;

/// <summary>
/// Загрузка выписки Альфа-Банка: выбор файла, счетов и категорий, затем итог.
/// </summary>
public partial class StatementImportForm : LocalizedComponentBase<BudgetMudTexts>
{
    // Счёт выписки и то, что пользователь для него выбрал.
    private sealed class AccountChoice
    {
        private bool _isBalanceTouched;

        public StatementAccount Source { get; }

        public Guid TargetId { get; set; }

        public string? Name { get; set; }

        public decimal? Balance { get; private set; }

        public bool IsNameMissing => TargetId == _newAccount && string.IsNullOrWhiteSpace(Name);

        // В выписке остатка нет. Без него новый счёт показывал бы только разницу пополнений и списаний.
        public bool IsBalanceInvalid => TargetId != _skippedAccount && Balance is null && (TargetId == _newAccount || _isBalanceTouched);

        // На выбранный счёт эту выписку ещё не загружали, но на нём могут быть операции, введённые вручную.
        public bool IsFirstImport => TargetId != _newAccount && TargetId != _skippedAccount && TargetId != Source.AccountId;

        public AccountChoice(StatementAccount source, Guid targetId)
        {
            Source = source;
            TargetId = targetId;
            Name = source.Name.Length > BudgetLimits.ACCOUNT_NAME_MAX_LENGTH ? source.Name[..BudgetLimits.ACCOUNT_NAME_MAX_LENGTH] : source.Name;
        }

        public void SetBalance(decimal? balance)
        {
            Balance = balance;
            _isBalanceTouched = true;
        }
    }

    private const int ACCOUNT_DIGITS = 4;

    private static readonly Guid _newAccount = Guid.Empty;
    private static readonly Guid _skippedAccount = Guid.AllBitsSet;

    private byte[] _file = [];
    private string? _fileName;
    private StatementPreview? _preview;
    private AccountChoice[] _choices = [];
    private ImportResult? _result;
    private string? _failure;
    private bool _useBankCategories;
    private bool _isChecked;
    private bool _isBusy;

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
            _choices = _preview?.Accounts
                .Select(account => new AccountChoice(account, account.AccountId ?? _newAccount))
                .ToArray()
                ?? [];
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

        if (_isBusy || _choices.Any(choice => choice.IsNameMissing || choice.IsBalanceInvalid))
        {
            return;
        }

        ImportStatementRequest request = new()
        {
            File = _file,
            Today = Today,
            UseBankCategories = _useBankCategories,
            Accounts = _choices
                .Where(choice => choice.TargetId != _skippedAccount)
                .Select(choice => new ImportAccountRequest()
                {
                    Number = choice.Source.Number,
                    AccountId = choice.TargetId == _newAccount ? null : choice.TargetId,
                    Name = choice.TargetId == _newAccount ? choice.Name : null,
                    Balance = GetKind(choice.TargetId).ConvertAmount(choice.Balance),
                })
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
        _result = null;
        _failure = null;
        _isChecked = false;
    }

    // От вида счёта зависит, что вводится: остаток или долг.
    private AccountKindInput GetKind(Guid id)
    {
        return Accounts.FirstOrDefault(account => account.Id == id) is CreditAccountDetails credit
            ? new CreditAccountInput(credit)
            : new OrdinaryAccountInput();
    }

    private string GetTargetName(Guid id)
    {
        if (id == _newAccount)
        {
            return Localizer[BudgetMudTexts.NEW_ACCOUNT];
        }

        return id == _skippedAccount
            ? Localizer[BudgetMudTexts.IMPORT_SKIP]
            : Accounts.FirstOrDefault(account => account.Id == id)?.Name ?? string.Empty;
    }

    private string? GetError(bool isInvalid, string key)
    {
        return _isChecked && isInvalid ? Localizer[key].Value : null;
    }

    private static string GetDigits(string number)
    {
        return number.Length > ACCOUNT_DIGITS ? $"··{number[^ACCOUNT_DIGITS..]}" : number;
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
