using Janus.Api.Resources;
using Janus.Api.Services;
using Janus.Budget.Contracts;
using Janus.ServiceDefaults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.Extensions.Localization;

namespace Janus.Api.Controllers;

/// <summary>
/// Возвращает бумаги, сделки и историю стоимости брокерского счёта.
/// </summary>
/// <exception cref="ArgumentNullException"/>
[Route("api/accounts/{id:guid}")]
public sealed class BrokerageController : BudgetController
{
    private readonly BrokerageReader _reader;

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="BrokerageController"/>.
    /// </summary>
    /// <param name="services">Поставщик служб запроса.</param>
    /// <param name="localizer">Словарь текстов.</param>
    /// <exception cref="ArgumentNullException">Выбрасывается, если любой из аргументов равен <see langword="null"/>.</exception>
    public BrokerageController(IServiceProvider services, IStringLocalizer<ApiTexts> localizer)
        : base(localizer)
    {
        ArgumentNullException.ThrowIfNull(services);

        _reader = services.GetRequiredService<BrokerageReader>();
    }

    /// <summary>
    /// Возвращает бумаги, которые были на счёте в конце указанного дня, с последними известными ценами.
    /// </summary>
    /// <param name="id">Идентификатор счёта.</param>
    /// <param name="on">День.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>Бумаги по видам, в каждом виде сначала самые дорогие. Если такого счёта у пользователя нет, список пуст.</returns>
    [HttpGet("holdings")]
    public IAsyncEnumerable<HoldingDetails> GetHoldingsAsync(
        Guid id,
        [FromQuery][BindRequired] DateOnly on,
        CancellationToken cancellationToken)
    {
        return _reader.GetHoldingsAsync(UserId, id, on, cancellationToken).BufferAsync(cancellationToken);
    }

    /// <summary>
    /// Возвращает все сделки по счёту.
    /// </summary>
    /// <param name="id">Идентификатор счёта.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>Сделки от поздних к ранним. Если такого счёта у пользователя нет, список пуст.</returns>
    [HttpGet("trades")]
    public IAsyncEnumerable<TradeDetails> GetTradesAsync(Guid id, CancellationToken cancellationToken)
    {
        return _reader.GetTradesAsync(UserId, id, cancellationToken).BufferAsync(cancellationToken);
    }

    /// <summary>
    /// Возвращает стоимость счёта по дням: деньги и бумаги. Точек не больше <see cref="BudgetLimits.VALUE_HISTORY_MAX_POINTS"/>,
    /// последняя приходится на последний день периода.
    /// </summary>
    /// <param name="id">Идентификатор счёта.</param>
    /// <param name="from">Первый день периода. Дни до первой операции или сделки в ответ не входят.</param>
    /// <param name="to">Последний день периода.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>Стоимость по дням либо 400, если период задан неверно.</returns>
    [HttpGet("values")]
    public ActionResult<IAsyncEnumerable<AccountValue>> GetValuesAsync(
        Guid id,
        [FromQuery][BindRequired] DateOnly from,
        [FromQuery][BindRequired] DateOnly to,
        CancellationToken cancellationToken)
    {
        if (from > to)
        {
            return Refuse(ApiTexts.PERIOD_INVALID);
        }

        return Ok(_reader.GetValuesAsync(UserId, id, from, to, cancellationToken).BufferAsync(cancellationToken));
    }
}
