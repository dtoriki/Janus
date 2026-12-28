using Janus.Api.Resources;
using Janus.Api.Services;
using Janus.Budget.Contracts;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;

namespace Janus.Api.Controllers;

/// <summary>
/// Изменяет сделки пользователя с ценными бумагами.
/// </summary>
/// <exception cref="ArgumentNullException"/>
[Route("api/trades")]
public sealed class TradesController : BudgetController
{
    private readonly TradeWriter _writer;

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="TradesController"/>.
    /// </summary>
    /// <param name="services">Поставщик служб запроса.</param>
    /// <param name="localizer">Словарь текстов.</param>
    /// <exception cref="ArgumentNullException">Выбрасывается, если любой из аргументов равен <see langword="null"/>.</exception>
    public TradesController(IServiceProvider services, IStringLocalizer<ApiTexts> localizer)
        : base(localizer)
    {
        ArgumentNullException.ThrowIfNull(services);

        _writer = services.GetRequiredService<TradeWriter>();
    }

    /// <summary>
    /// Создаёт сделку.
    /// </summary>
    /// <param name="request">Данные сделки.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>Идентификатор сделки либо 400 с причиной отказа.</returns>
    [HttpPost]
    public async Task<ActionResult<Guid>> CreateAsync(SaveTradeRequest request, CancellationToken cancellationToken)
    {
        if (await _writer.ValidateAsync(UserId, null, request, cancellationToken).ConfigureAwait(false) is { } reason)
        {
            return Refuse(reason);
        }

        return await _writer.CreateAsync(UserId, request, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Изменяет сделку.
    /// </summary>
    /// <param name="id">Идентификатор сделки.</param>
    /// <param name="request">Новые данные сделки.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>204 при успехе, 400 с причиной отказа либо 404, если сделки у пользователя нет.</returns>
    [HttpPut("{id:guid}")]
    public async Task<IActionResult> UpdateAsync(Guid id, SaveTradeRequest request, CancellationToken cancellationToken)
    {
        if (await _writer.ValidateAsync(UserId, id, request, cancellationToken).ConfigureAwait(false) is { } reason)
        {
            return Refuse(reason);
        }

        return await _writer.UpdateAsync(UserId, id, request, cancellationToken).ConfigureAwait(false)
            ? NoContent()
            : NotFound();
    }

    /// <summary>
    /// Удаляет сделку.
    /// </summary>
    /// <param name="id">Идентификатор сделки.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>204 при успехе, 404, если сделки у пользователя нет, либо 409, если без неё бумаг не хватило бы на более поздние продажи.</returns>
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        TradeDeletionStatus status = await _writer.DeleteAsync(UserId, id, cancellationToken).ConfigureAwait(false);

        return status switch
        {
            TradeDeletionStatus.Deleted => NoContent(),
            TradeDeletionStatus.NotEnoughSecurities => Refuse(ApiTexts.NOT_ENOUGH_SECURITIES, StatusCodes.Status409Conflict),
            _ => NotFound(),
        };
    }
}
