namespace Janus.Quotes.Worker.Sources;

// Биржа и Банк России сообщают московское время. Оно не переводится на летнее.
internal static class MoscowTime
{
    public static readonly TimeSpan OFFSET = TimeSpan.FromHours(3);

    public static DateOnly GetToday(TimeProvider timeProvider)
    {
        return DateOnly.FromDateTime(timeProvider.GetUtcNow().ToOffset(OFFSET).DateTime);
    }

    /*
     * Для цены, у которой известен только день, берётся полдень: в любом часовом поясе от Лондона до Камчатки это тот же день.
     */
    public static DateTimeOffset GetNoon(DateOnly date)
    {
        return new DateTimeOffset(date, new TimeOnly(12, 0), OFFSET);
    }
}
