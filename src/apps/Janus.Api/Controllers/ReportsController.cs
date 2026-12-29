using Janus.Api.Resources;
using Janus.Api.Services;
using Janus.Budget.Contracts;
using Janus.ServiceDefaults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.Extensions.Localization;

namespace Janus.Api.Controllers;

/// <summary>
/// Возвращает отчёты для главной страницы: движение денег за период и остатки по дням.
/// </summary>
/// <exception cref="ArgumentNullException"/>
[Route("api/reports")]
public sealed class ReportsController : BudgetController
{
    private readonly BudgetReader _reader;

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="ReportsController"/>.
    /// </summary>
    /// <param name="services">Поставщик служб запроса.</param>
    /// <param name="localizer">Словарь текстов.</param>
    /// <exception cref="ArgumentNullException">Выбрасывается, если любой из аргументов равен <see langword="null"/>.</exception>
    public ReportsController(IServiceProvider services, IStringLocalizer<ApiTexts> localizer)
        : base(localizer)
    {
        ArgumentNullException.ThrowIfNull(services);

        _reader = services.GetRequiredService<BudgetReader>();
    }

    /// <summary>
    /// Возвращает доходы и расходы за период по категориям, MCC и названиям операций.
    /// </summary>
    /// <param name="from">Первый день периода.</param>
    /// <param name="to">Последний день периода.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>Движение денег либо 400, если период задан неверно.</returns>
    [HttpGet("flow")]
    public async Task<ActionResult<FlowReport>> GetFlowAsync(
        [FromQuery][BindRequired] DateOnly from,
        [FromQuery][BindRequired] DateOnly to,
        CancellationToken cancellationToken)
    {
        if (from > to)
        {
            return Refuse(ApiTexts.PERIOD_INVALID);
        }

        return await _reader.GetFlowAsync(UserId, from, to, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Возвращает остаток на одном счёте или общий остаток в конце каждого дня периода.
    /// </summary>
    /// <param name="from">Первый день периода.</param>
    /// <param name="to">Последний день периода.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <param name="accountId">Счёт, остаток которого нужен. По умолчанию считается общий остаток: обычные счета и стоимость брокерских, без кредитных.</param>
    /// <returns>Остатки по дням либо 400, если период задан неверно или длиннее <see cref="BudgetLimits.BALANCE_MAX_DAYS"/> дней.</returns>
    [HttpGet("balance")]
    public ActionResult<IAsyncEnumerable<DailyBalance>> GetBalanceAsync(
        [FromQuery][BindRequired] DateOnly from,
        [FromQuery][BindRequired] DateOnly to,
        CancellationToken cancellationToken,
        [FromQuery] Guid? accountId = null)
    {
        if (from > to || to.DayNumber - from.DayNumber >= BudgetLimits.BALANCE_MAX_DAYS)
        {
            return Refuse(ApiTexts.PERIOD_INVALID);
        }

        return Ok(_reader.GetDailyBalancesAsync(UserId, from, to, accountId, cancellationToken).BufferAsync(cancellationToken));
    }
}
