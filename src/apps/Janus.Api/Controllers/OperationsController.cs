using System.ComponentModel.DataAnnotations;
using Janus.Api.Resources;
using Janus.Api.Services;
using Janus.Budget.Contracts;
using Janus.ServiceDefaults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.Extensions.Localization;

namespace Janus.Api.Controllers;

/// <summary>
/// Возвращает и изменяет операции пользователя: доходы, расходы, переводы и плановые платежи.
/// </summary>
/// <exception cref="ArgumentNullException"/>
[Route("api/operations")]
public sealed class OperationsController : BudgetController
{
    private readonly BudgetReader _reader;
    private readonly BudgetWriter _writer;
    private readonly OperationSearcher _searcher;
    private readonly OperationCardReader _cards;

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="OperationsController"/>.
    /// </summary>
    /// <param name="services">Поставщик служб запроса.</param>
    /// <param name="localizer">Словарь текстов.</param>
    /// <exception cref="ArgumentNullException">Выбрасывается, если любой из аргументов равен <see langword="null"/>.</exception>
    public OperationsController(IServiceProvider services, IStringLocalizer<ApiTexts> localizer)
        : base(localizer)
    {
        ArgumentNullException.ThrowIfNull(services);

        _reader = services.GetRequiredService<BudgetReader>();
        _writer = services.GetRequiredService<BudgetWriter>();
        _searcher = services.GetRequiredService<OperationSearcher>();
        _cards = services.GetRequiredService<OperationCardReader>();
    }

    /// <summary>
    /// Возвращает операции за период.
    /// </summary>
    /// <param name="from">Первый день периода.</param>
    /// <param name="to">Последний день периода.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <param name="limit">Наибольшее число операций в ответе.</param>
    /// <param name="oldestFirst">Признак порядка от ранних операций к поздним. По умолчанию сначала идут поздние.</param>
    /// <param name="accountId">Счёт, операции которого нужны. По умолчанию возвращаются операции всех счетов.</param>
    /// <returns>Операции за период.</returns>
    [HttpGet]
    public IAsyncEnumerable<OperationDetails> GetAsync(
        [FromQuery][BindRequired] DateOnly from,
        [FromQuery][BindRequired] DateOnly to,
        CancellationToken cancellationToken,
        [FromQuery][Range(1, BudgetLimits.OPERATIONS_PAGE_MAX_SIZE)] int limit = BudgetLimits.OPERATIONS_PAGE_MAX_SIZE,
        [FromQuery] bool oldestFirst = false,
        [FromQuery] Guid? accountId = null)
    {
        return _reader.GetOperationsAsync(UserId, from, to, limit, oldestFirst, accountId, cancellationToken).BufferAsync(cancellationToken);
    }

    /// <summary>
    /// Ищет среди всех операций пользователя, включая плановые. Операция подходит, если каждое слово текста найдено
    /// в её названии, категории, счёте, MCC или сумме.
    /// </summary>
    /// <param name="text">Искомый текст.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <param name="skip">Число найденных операций, которые нужно пропустить.</param>
    /// <param name="limit">Наибольшее число операций в ответе.</param>
    /// <returns>Итоги по всем найденным операциям и запрошенная их часть.</returns>
    [HttpGet("search")]
    public Task<OperationSearchResult> SearchAsync(
        [FromQuery][Required][StringLength(BudgetLimits.SEARCH_TEXT_MAX_LENGTH)] string text,
        CancellationToken cancellationToken,
        [FromQuery][Range(0, int.MaxValue)] int skip = 0,
        [FromQuery][Range(1, BudgetLimits.OPERATIONS_PAGE_MAX_SIZE)] int limit = BudgetLimits.OPERATIONS_PAGE_MAX_SIZE)
    {
        return _searcher.SearchAsync(UserId, text, skip, limit, cancellationToken);
    }

    /// <summary>
    /// Возвращает категории операций с указанным названием и число операций в каждой. Регистр в названии важен.
    /// </summary>
    /// <param name="kind">Вид операций.</param>
    /// <param name="title">Название операций.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <param name="exceptId">Операция, которую считать не нужно.</param>
    /// <param name="accountId">Счёт, проведённые операции которого нужно посчитать, либо <see langword="null"/> для всех операций.</param>
    /// <returns>Число операций по категориям.</returns>
    [HttpGet("same-title")]
    public IAsyncEnumerable<SameTitleCount> GetSameTitleCountsAsync(
        [FromQuery][BindRequired] OperationKind kind,
        [FromQuery][BindRequired] string title,
        CancellationToken cancellationToken,
        [FromQuery] Guid? exceptId = null,
        [FromQuery] Guid? accountId = null)
    {
        return _reader.GetSameTitleCountsAsync(UserId, kind, title, exceptId, accountId, cancellationToken).BufferAsync(cancellationToken);
    }

    /// <summary>
    /// Возвращает всё, что известно об операции: остатки счетов до и после неё и строки выписки, из которых она собрана.
    /// </summary>
    /// <param name="id">Идентификатор операции.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>Данные операции либо 404, если её у пользователя нет.</returns>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<OperationCard>> GetCardAsync(Guid id, CancellationToken cancellationToken)
    {
        OperationCard? card = await _cards.FindAsync(UserId, id, cancellationToken).ConfigureAwait(false);

        return card is null ? NotFound() : card;
    }

    /// <summary>
    /// Создаёт операцию.
    /// </summary>
    /// <param name="request">Данные операции.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>Идентификатор операции либо 400 с причиной отказа.</returns>
    [HttpPost]
    public async Task<ActionResult<Guid>> CreateAsync(SaveOperationRequest request, CancellationToken cancellationToken)
    {
        if (await _writer.ValidateAsync(UserId, request, cancellationToken).ConfigureAwait(false) is { } reason)
        {
            return Refuse(reason);
        }

        return await _writer.CreateOperationAsync(UserId, request, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Изменяет операцию.
    /// </summary>
    /// <param name="id">Идентификатор операции.</param>
    /// <param name="request">Новые данные операции.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>204 при успехе, 400 с причиной отказа либо 404, если операции у пользователя нет.</returns>
    [HttpPut("{id:guid}")]
    public async Task<IActionResult> UpdateAsync(Guid id, SaveOperationRequest request, CancellationToken cancellationToken)
    {
        if (await _writer.ValidateAsync(UserId, request, cancellationToken).ConfigureAwait(false) is { } reason)
        {
            return Refuse(reason);
        }

        return await _writer.UpdateOperationAsync(UserId, id, request, cancellationToken).ConfigureAwait(false)
            ? NoContent()
            : NotFound();
    }

    /// <summary>
    /// Удаляет операцию.
    /// </summary>
    /// <param name="id">Идентификатор операции.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>204 при успехе либо 404, если операции у пользователя нет.</returns>
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        return await _writer.DeleteOperationAsync(UserId, id, cancellationToken).ConfigureAwait(false)
            ? NoContent()
            : NotFound();
    }
}
