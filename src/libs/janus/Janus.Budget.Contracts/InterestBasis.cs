using System.Text.Json.Serialization;

namespace Janus.Budget.Contracts;

/// <summary>
/// Остаток, на который банк начисляет проценты.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<InterestBasis>))]
public enum InterestBasis
{
    /// <summary>
    /// Остаток на начало каждого дня.
    /// </summary>
    DailyBalance,

    /// <summary>
    /// Наименьший остаток на начало дня за месяц.
    /// </summary>
    MonthlyMinimum,
}
