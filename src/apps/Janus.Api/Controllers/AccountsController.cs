using Janus.Api.Resources;
using Janus.Api.Services;
using Janus.Budget.Contracts;
using Janus.ServiceDefaults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.Extensions.Localization;

namespace Janus.Api.Controllers;

/// <summary>
/// Возвращает и изменяет счета пользователя.
/// </summary>
/// <exception cref="ArgumentNullException"/>
[Route("api/accounts")]
public sealed class AccountsController : BudgetController
{
    private readonly BudgetReader _reader;
    private readonly BudgetWriter _writer;

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="AccountsController"/>.
    /// </summary>
    /// <param name="services">Поставщик служб запроса.</param>
    /// <param name="localizer">Словарь текстов.</param>
    /// <exception cref="ArgumentNullException">Выбрасывается, если любой из аргументов равен <see langword="null"/>.</exception>
    public AccountsController(IServiceProvider services, IStringLocalizer<ApiTexts> localizer)
        : base(localizer)
    {
        ArgumentNullException.ThrowIfNull(services);

        _reader = services.GetRequiredService<BudgetReader>();
        _writer = services.GetRequiredService<BudgetWriter>();
    }

    /// <summary>
    /// Возвращает счета с остатками на указанный день.
    /// </summary>
    /// <param name="on">День. Его задаёт клиент: «сегодня» зависит от часового пояса пользователя.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>Счета в порядке создания.</returns>
    [HttpGet]
    public IAsyncEnumerable<AccountDetails> GetAsync([FromQuery][BindRequired] DateOnly on, CancellationToken cancellationToken)
    {
        return _reader.GetAccountsAsync(UserId, on, cancellationToken).BufferAsync(cancellationToken);
    }

    /// <summary>
    /// Возвращает движение денег по счёту за период.
    /// </summary>
    /// <param name="id">Идентификатор счёта.</param>
    /// <param name="from">Первый день периода.</param>
    /// <param name="to">Последний день периода.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>Движение денег, 400, если период задан неверно, либо 404, если счёта у пользователя нет.</returns>
    [HttpGet("{id:guid}/report")]
    public async Task<ActionResult<AccountReport>> GetReportAsync(
        Guid id,
        [FromQuery][BindRequired] DateOnly from,
        [FromQuery][BindRequired] DateOnly to,
        CancellationToken cancellationToken)
    {
        if (from > to)
        {
            return Refuse(ApiTexts.PERIOD_INVALID);
        }

        AccountReport? report = await _reader.GetAccountReportAsync(UserId, id, from, to, cancellationToken).ConfigureAwait(false);

        return report is null ? NotFound() : report;
    }

    /// <summary>
    /// Создаёт счёт.
    /// </summary>
    /// <param name="request">Данные счёта.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>Идентификатор счёта либо 400 с причиной отказа.</returns>
    [HttpPost]
    public async Task<ActionResult<Guid>> CreateAsync(SaveAccountRequest request, CancellationToken cancellationToken)
    {
        if (_writer.Validate(request) is { } reason)
        {
            return Refuse(reason);
        }

        if (await _writer.ValidateContractsAsync(UserId, null, request, cancellationToken).ConfigureAwait(false) is { } obstacle)
        {
            return Refuse(obstacle);
        }

        return await _writer.CreateAccountAsync(UserId, request, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Изменяет название, начальный остаток, банк, вид счёта и его данные.
    /// </summary>
    /// <param name="id">Идентификатор счёта.</param>
    /// <param name="request">Новые данные счёта.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>204 при успехе, 400 с причиной отказа либо 404, если счёта у пользователя нет.</returns>
    [HttpPut("{id:guid}")]
    public async Task<IActionResult> UpdateAsync(Guid id, SaveAccountRequest request, CancellationToken cancellationToken)
    {
        if (_writer.Validate(request) is { } reason)
        {
            return Refuse(reason);
        }

        if (await _writer.ValidateChangeAsync(UserId, id, request, cancellationToken).ConfigureAwait(false) is { } obstacle)
        {
            return Refuse(obstacle);
        }

        return await _writer.UpdateAccountAsync(UserId, id, request, cancellationToken).ConfigureAwait(false)
            ? NoContent()
            : NotFound();
    }

    /// <summary>
    /// Закрывает счёт, на котором не осталось денег, бумаг и плановых платежей.
    /// </summary>
    /// <param name="id">Идентификатор счёта.</param>
    /// <param name="on">Сегодняшний день пользователя.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>204 при успехе, 404, если счёта у пользователя нет, либо 409, если на счёте есть деньги, долг, бумаги или плановые платежи.</returns>
    [HttpPut("{id:guid}/closed")]
    public async Task<IActionResult> CloseAsync(Guid id, [FromQuery][BindRequired] DateOnly on, CancellationToken cancellationToken)
    {
        AccountClosingStatus status = await _writer.CloseAccountAsync(UserId, id, on, cancellationToken).ConfigureAwait(false);

        return status switch
        {
            AccountClosingStatus.Closed => NoContent(),
            AccountClosingStatus.HasMoney => Refuse(ApiTexts.ACCOUNT_HAS_MONEY, StatusCodes.Status409Conflict),
            AccountClosingStatus.HasAssets => Refuse(ApiTexts.ACCOUNT_HAS_ASSETS, StatusCodes.Status409Conflict),
            AccountClosingStatus.NegativeBalance => Refuse(ApiTexts.ACCOUNT_BALANCE_NEGATIVE, StatusCodes.Status409Conflict),
            _ => NotFound(),
        };
    }

    /// <summary>
    /// Открывает закрытый счёт снова.
    /// </summary>
    /// <param name="id">Идентификатор счёта.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>204 при успехе либо 404, если счёта у пользователя нет.</returns>
    [HttpDelete("{id:guid}/closed")]
    public async Task<IActionResult> ReopenAsync(Guid id, CancellationToken cancellationToken)
    {
        return await _writer.ReopenAccountAsync(UserId, id, cancellationToken).ConfigureAwait(false)
            ? NoContent()
            : NotFound();
    }

    /// <summary>
    /// Удаляет счёт без операций и сделок.
    /// </summary>
    /// <param name="id">Идентификатор счёта.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>204 при успехе, 404, если счёта у пользователя нет, либо 409, если по счёту есть операции или сделки.</returns>
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        AccountDeletionStatus status = await _writer.DeleteAccountAsync(UserId, id, cancellationToken).ConfigureAwait(false);

        return status switch
        {
            AccountDeletionStatus.Deleted => NoContent(),
            AccountDeletionStatus.HasOperations => Refuse(ApiTexts.ACCOUNT_HAS_OPERATIONS, StatusCodes.Status409Conflict),
            _ => NotFound(),
        };
    }
}
