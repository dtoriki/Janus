using Janus.Api.Resources;
using Janus.Api.Services;
using Janus.Api.Statements;
using Janus.Budget.Contracts;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;

namespace Janus.Api.Controllers;

/// <summary>
/// Загружает операции из выписки Альфа-Банка в формате XLSX. Сам файл не сохраняется.
/// </summary>
/// <exception cref="ArgumentNullException"/>
[Route("api/statements/alfa-bank")]
public sealed class StatementsController : BudgetController
{
    private readonly StatementImporter _importer;

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="StatementsController"/>.
    /// </summary>
    /// <param name="services">Поставщик служб запроса.</param>
    /// <param name="localizer">Словарь текстов.</param>
    /// <exception cref="ArgumentNullException">Выбрасывается, если любой из аргументов равен <see langword="null"/>.</exception>
    public StatementsController(IServiceProvider services, IStringLocalizer<ApiTexts> localizer)
        : base(localizer)
    {
        ArgumentNullException.ThrowIfNull(services);

        _importer = services.GetRequiredService<StatementImporter>();
    }

    /// <summary>
    /// Возвращает период, счета и итоги выписки, ничего не изменяя.
    /// </summary>
    /// <param name="request">Файл выписки.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>Содержание выписки либо 400 с причиной отказа.</returns>
    [HttpPost("preview")]
    public async Task<ActionResult<StatementPreview>> PreviewAsync(PreviewStatementRequest request, CancellationToken cancellationToken)
    {
        try
        {
            return await _importer.PreviewAsync(UserId, AlfaBankStatement.Parse(request.File), cancellationToken).ConfigureAwait(false);
        }
        catch (StatementFormatException exception)
        {
            return Refuse(exception);
        }
    }

    /// <summary>
    /// Загружает операции выписки. Загруженные раньше не повторяются.
    /// </summary>
    /// <param name="request">Файл выписки и выбор пользователя.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>Итог загрузки либо 400 с причиной отказа. При отказе ничего не изменяется.</returns>
    [HttpPost]
    public async Task<ActionResult<ImportResult>> ImportAsync(ImportStatementRequest request, CancellationToken cancellationToken)
    {
        try
        {
            BankStatement statement = AlfaBankStatement.Parse(request.File);

            if (await _importer.ValidateAsync(UserId, request, statement, cancellationToken).ConfigureAwait(false) is { } reason)
            {
                return Refuse(reason);
            }

            return await _importer.ImportAsync(UserId, request, statement, cancellationToken).ConfigureAwait(false);
        }
        catch (StatementFormatException exception)
        {
            return Refuse(exception);
        }
    }

    private ObjectResult Refuse(StatementFormatException exception)
    {
        return exception.Row is { } row ? Refuse(exception.TextKey, arguments: row) : Refuse(exception.TextKey);
    }
}
