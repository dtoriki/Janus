using Janus.Budget.Data;
using Janus.Budget.Data.Entities;
using Janus.Quotes.Worker.Sources;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Janus.Quotes.Worker.Updates;

/*
 * Переносит бумаги с биржи в справочник. Бумаги, которых на бирже больше нет, остаются: по ним могут быть сделки.
 */
internal sealed class SecurityDirectory
{
    private readonly JanusBudgetContext _context;
    private readonly ExchangeClient _exchange;
    private readonly QuoteUpdateOptions _options;

    public SecurityDirectory(JanusBudgetContext context, ExchangeClient exchange, IOptions<QuoteUpdateOptions> options)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(exchange);
        ArgumentNullException.ThrowIfNull(options);

        _context = context;
        _exchange = exchange;
        _options = options.Value;
    }

    // Возвращает число добавленных и изменённых записей.
    public async Task<int> UpdateAsync(CancellationToken cancellationToken)
    {
        // Массив нужен: справочник меняется, только если ответили все режимы торгов.
        ExchangeSecurity[] securities = await _options.Boards
            .ToAsyncEnumerable()
            .SelectMany(board => _exchange.GetSecuritiesAsync(board, cancellationToken))
            .DistinctBy(security => security.Code)
            .ToArrayAsync(cancellationToken)
            .ConfigureAwait(false);
        Dictionary<string, SecurityEntity> known = await _context.Securities
            .ToDictionaryAsync(security => security.Code, cancellationToken)
            .ConfigureAwait(false);
        foreach (ExchangeSecurity security in securities)
        {
            if (!known.TryGetValue(security.Code, out SecurityEntity? entity))
            {
                entity = new SecurityEntity() { Id = Guid.CreateVersion7(), Code = security.Code };
                _context.Securities.Add(entity);
            }

            entity.Kind = security.Kind;
            entity.Name = security.Name;
            entity.FullName = security.FullName;
            entity.Isin = security.Isin;
        }

        return await _context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}
