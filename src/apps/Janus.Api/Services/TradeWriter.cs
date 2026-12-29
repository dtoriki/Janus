using Janus.Api.Resources;
using Janus.Budget.Contracts;
using Janus.Budget.Data;
using Janus.Budget.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Janus.Api.Services;

/*
 * Изменяет сделки одного пользователя. После любого изменения бумаг в каждый из дней должно хватать на все продажи.
 * Метод проверки возвращает ключ текста с причиной отказа или null.
 */
internal sealed class TradeWriter
{
    private readonly JanusBudgetContext _context;
    private readonly TimeProvider _timeProvider;

    public TradeWriter(JanusBudgetContext context, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _context = context;
        _timeProvider = timeProvider;
    }

    // Для новой сделки id равен null.
    public async Task<string?> ValidateAsync(Guid userId, Guid? id, SaveTradeRequest request, CancellationToken cancellationToken)
    {
        if (request.Amount <= 0 || !BudgetWriter.IsAmountValid(request.Amount) || request.Fee < 0 || !BudgetWriter.IsAmountValid(request.Fee))
        {
            return ApiTexts.AMOUNT_INVALID;
        }

        // Часовой пояс пользователя неизвестен: на востоке уже может быть завтра.
        DateOnly lastDay = DateOnly.FromDateTime(_timeProvider.GetUtcNow().UtcDateTime).AddDays(1);
        if (request.Date == default || request.Date > lastDay)
        {
            return ApiTexts.TRADE_DATE_INVALID;
        }

        bool isBrokerage = await _context.Accounts
            .AnyAsync(
                account => account.Id == request.AccountId
                    && account.UserId == userId
                    && _context.BrokerageAccounts.Any(brokerage => brokerage.Id == account.Id),
                cancellationToken)
            .ConfigureAwait(false);
        if (!isBrokerage)
        {
            return ApiTexts.TRADE_ACCOUNT_INVALID;
        }

        if (!await _context.Securities.AnyAsync(security => security.Id == request.SecurityId, cancellationToken).ConfigureAwait(false))
        {
            return ApiTexts.SECURITY_NOT_FOUND;
        }

        TradeEntity[] others = await GetOthers(userId, request.AccountId, request.SecurityId, id).ToArrayAsync(cancellationToken).ConfigureAwait(false);
        TradeEntity changed = new();
        Apply(changed, request);
        TradeEntity? previous = id is null ? null : await FindAsync(userId, id.Value, cancellationToken).ConfigureAwait(false);
        bool isEnough = Position.IsEnough([.. others, changed])
            && (previous is null || IsSamePosition(previous, request) || await IsEnoughWithoutAsync(previous, cancellationToken).ConfigureAwait(false));

        return isEnough ? null : ApiTexts.NOT_ENOUGH_SECURITIES;
    }

    public async Task<Guid> CreateAsync(Guid userId, SaveTradeRequest request, CancellationToken cancellationToken)
    {
        TradeEntity trade = new() { Id = Guid.CreateVersion7(), UserId = userId };
        Apply(trade, request);
        _context.Trades.Add(trade);
        await _context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return trade.Id;
    }

    public Task<bool> UpdateAsync(Guid userId, Guid id, SaveTradeRequest request, CancellationToken cancellationToken)
    {
        return ConflictRetry.RunAsync(_context, () => UpdateOnceAsync(userId, id, request, cancellationToken));
    }

    public Task<TradeDeletionStatus> DeleteAsync(Guid userId, Guid id, CancellationToken cancellationToken)
    {
        return ConflictRetry.RunAsync(_context, () => DeleteOnceAsync(userId, id, cancellationToken));
    }

    private async Task<bool> UpdateOnceAsync(Guid userId, Guid id, SaveTradeRequest request, CancellationToken cancellationToken)
    {
        TradeEntity? trade = await FindAsync(userId, id, cancellationToken).ConfigureAwait(false);
        if (trade is null)
        {
            return false;
        }

        Apply(trade, request);
        await _context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return true;
    }

    private async Task<TradeDeletionStatus> DeleteOnceAsync(Guid userId, Guid id, CancellationToken cancellationToken)
    {
        TradeEntity? trade = await FindAsync(userId, id, cancellationToken).ConfigureAwait(false);
        if (trade is null)
        {
            return TradeDeletionStatus.NotFound;
        }

        if (!await IsEnoughWithoutAsync(trade, cancellationToken).ConfigureAwait(false))
        {
            return TradeDeletionStatus.NotEnoughSecurities;
        }

        _context.Trades.Remove(trade);
        await _context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return TradeDeletionStatus.Deleted;
    }

    private Task<TradeEntity?> FindAsync(Guid userId, Guid id, CancellationToken cancellationToken)
    {
        return _context.Trades.FirstOrDefaultAsync(trade => trade.Id == id && trade.UserId == userId, cancellationToken);
    }

    private async Task<bool> IsEnoughWithoutAsync(TradeEntity trade, CancellationToken cancellationToken)
    {
        return Position.IsEnough(
            await GetOthers(trade.UserId, trade.AccountId, trade.SecurityId, trade.Id).ToArrayAsync(cancellationToken).ConfigureAwait(false));
    }

    // Возвращает сделки с той же бумагой на том же счёте, кроме указанной.
    private IQueryable<TradeEntity> GetOthers(Guid userId, Guid accountId, Guid securityId, Guid? exceptId)
    {
        return _context.Trades
            .AsNoTracking()
            .Where(trade => trade.UserId == userId && trade.AccountId == accountId && trade.SecurityId == securityId && trade.Id != exceptId);
    }

    private static bool IsSamePosition(TradeEntity trade, SaveTradeRequest request)
    {
        return trade.AccountId == request.AccountId && trade.SecurityId == request.SecurityId;
    }

    private static void Apply(TradeEntity trade, SaveTradeRequest request)
    {
        trade.AccountId = request.AccountId;
        trade.SecurityId = request.SecurityId;
        trade.Kind = request.Kind;
        trade.Date = request.Date;
        trade.Quantity = request.Quantity;
        trade.Amount = request.Amount;
        trade.Fee = request.Fee;
        trade.AffectsMoney = request.AffectsMoney;
    }
}
