using Janus.Api.Resources;
using Janus.Api.Services;
using Janus.Budget.Contracts;
using Janus.ServiceDefaults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;

namespace Janus.Api.Controllers;

/// <summary>
/// Возвращает справочник MCC, общий для всех пользователей.
/// </summary>
/// <exception cref="ArgumentNullException"/>
[Route("api/mcc")]
public sealed class MccController : BudgetController
{
    private readonly BudgetReader _reader;

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="MccController"/>.
    /// </summary>
    /// <param name="services">Поставщик служб запроса.</param>
    /// <param name="localizer">Словарь текстов.</param>
    /// <exception cref="ArgumentNullException">Выбрасывается, если любой из аргументов равен <see langword="null"/>.</exception>
    public MccController(IServiceProvider services, IStringLocalizer<ApiTexts> localizer)
        : base(localizer)
    {
        ArgumentNullException.ThrowIfNull(services);

        _reader = services.GetRequiredService<BudgetReader>();
    }

    /// <summary>
    /// Возвращает виды торговых точек.
    /// </summary>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>Записи справочника по возрастанию кода.</returns>
    [HttpGet]
    public IAsyncEnumerable<MccDetails> GetAsync(CancellationToken cancellationToken)
    {
        return _reader.GetMccsAsync(cancellationToken).BufferAsync(cancellationToken);
    }
}
