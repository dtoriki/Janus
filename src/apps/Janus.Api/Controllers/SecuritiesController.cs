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
/// Ищет ценные бумаги в общем справочнике и возвращает их цены.
/// </summary>
/// <exception cref="ArgumentNullException"/>
[Route("api/securities")]
public sealed class SecuritiesController : BudgetController
{
    private readonly BrokerageReader _reader;

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="SecuritiesController"/>.
    /// </summary>
    /// <param name="services">Поставщик служб запроса.</param>
    /// <param name="localizer">Словарь текстов.</param>
    /// <exception cref="ArgumentNullException">Выбрасывается, если любой из аргументов равен <see langword="null"/>.</exception>
    public SecuritiesController(IServiceProvider services, IStringLocalizer<ApiTexts> localizer)
        : base(localizer)
    {
        ArgumentNullException.ThrowIfNull(services);

        _reader = services.GetRequiredService<BrokerageReader>();
    }

    /// <summary>
    /// Ищет бумаги, у которых каждое слово текста найдено в коде, ISIN или названии.
    /// </summary>
    /// <param name="text">Искомый текст.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <param name="limit">Наибольшее число бумаг в ответе.</param>
    /// <returns>Найденные бумаги с последними известными ценами: сначала совпавшая по коду, затем акции, фонды и облигации.</returns>
    [HttpGet]
    public IAsyncEnumerable<SecurityDetails> SearchAsync(
        [FromQuery][Required][StringLength(BudgetLimits.SEARCH_TEXT_MAX_LENGTH)] string text,
        CancellationToken cancellationToken,
        [FromQuery][Range(1, BudgetLimits.SECURITIES_PAGE_MAX_SIZE)] int limit = BudgetLimits.SECURITIES_PAGE_MAX_SIZE)
    {
        return _reader.SearchSecuritiesAsync(text, limit, cancellationToken).BufferAsync(cancellationToken);
    }

    /// <summary>
    /// Возвращает открытие, максимум, минимум и закрытие бумаги по торговым дням. Они известны только для бумаг, по которым есть сделки.
    /// </summary>
    /// <param name="id">Идентификатор бумаги.</param>
    /// <param name="from">Первый день периода.</param>
    /// <param name="to">Последний день периода.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>Цены от ранних к поздним либо 400, если период задан неверно. Для неизвестной бумаги список пуст.</returns>
    [HttpGet("{id:guid}/candles")]
    public ActionResult<IAsyncEnumerable<SecurityCandle>> GetCandlesAsync(
        Guid id,
        [FromQuery][BindRequired] DateOnly from,
        [FromQuery][BindRequired] DateOnly to,
        CancellationToken cancellationToken)
    {
        if (from > to)
        {
            return Refuse(ApiTexts.PERIOD_INVALID);
        }

        return Ok(_reader.GetCandlesAsync(id, from, to, cancellationToken).BufferAsync(cancellationToken));
    }
}
