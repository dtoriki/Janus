namespace Janus.Budget.Contracts;

/// <summary>
/// Вычисляет беспроцентный период кредитного счёта.
/// </summary>
public static class GracePeriod
{
    /// <summary>
    /// Возвращает последний день беспроцентного периода. Период один на весь долг и отсчитывается со дня, в который долг появился.
    /// </summary>
    /// <param name="debtSince">День, в который появился долг.</param>
    /// <param name="days">Длина периода в днях.</param>
    /// <returns>День, который наступает через <paramref name="days"/> дней после появления долга.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Выбрасывается, если последний день выходит за пределы календаря.</exception>
    public static DateOnly GetEnd(DateOnly debtSince, int days)
    {
        return debtSince.AddDays(days);
    }
}
