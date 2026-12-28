using Microsoft.Extensions.Options;

namespace Janus.Quotes.Worker.Updates;

internal sealed class QuoteUpdateOptionsValidator : IValidateOptions<QuoteUpdateOptions>
{
    public ValidateOptionsResult Validate(string? name, QuoteUpdateOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        TimeSpan[] periods = [options.Interval, options.DirectoryInterval, options.HistoryInterval, options.RequestTimeout];
        if (periods.Any(period => period <= TimeSpan.Zero))
        {
            return ValidateOptionsResult.Fail($"Все промежутки секции '{QuoteUpdateOptions.SECTION_NAME}' должны быть больше нуля.");
        }

        if (options.ExchangeAddress is not { IsAbsoluteUri: true } || options.RatesAddress is not { IsAbsoluteUri: true })
        {
            return ValidateOptionsResult.Fail($"В секции '{QuoteUpdateOptions.SECTION_NAME}' нужны полные адреса биржи и курсов валют.");
        }

        return options.Boards.Length > 0 && options.HistoryBoards.Length > 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail($"В секции '{QuoteUpdateOptions.SECTION_NAME}' не указаны режимы торгов.");
    }
}
