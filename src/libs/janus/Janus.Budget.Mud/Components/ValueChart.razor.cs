using System.Globalization;
using Dtoriki.Blazor.Localization;
using Janus.Budget.Contracts;
using Janus.Budget.Mud.Resources;
using Microsoft.AspNetCore.Components;

namespace Janus.Budget.Mud.Components;

/// <summary>
/// График стоимости брокерского счёта по дням. Подсказка делит стоимость на бумаги и свободные деньги.
/// </summary>
/// <remarks>
/// Шкала начинается не с нуля. Для графика нужно хотя бы два дня, иначе вместо него выводится пояснение.
/// </remarks>
public partial class ValueChart : LocalizedComponentBase<BudgetMudTexts>
{
    private TimelineScale _scale = default!;
    private string _line = string.Empty;
    private AccountValue? _pointed;
    private IReadOnlyList<AccountValue>? _shownValues;

    /// <summary>
    /// Возвращает или задаёт стоимость счёта, упорядоченную по дням.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public IReadOnlyList<AccountValue> Values { get; set; } = [];

    /// <summary>
    /// Возвращает или задаёт сегодняшний день пользователя.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public DateOnly Today { get; set; }

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="ValueChart"/>.
    /// </summary>
    public ValueChart()
    {
    }

    /// <inheritdoc/>
    protected override void OnParametersSet()
    {
        if (_shownValues == Values)
        {
            return;
        }

        // Цены обновляются каждую минуту, и подсказка под курсором остаётся на прежнем дне.
        _shownValues = Values;
        _pointed = Values.FirstOrDefault(value => value.Date == _pointed?.Date);

        if (Values.Count > 1)
        {
            _scale = TimelineScale.Create(Values);
            _line = string.Join(' ', Values.Select(value => $"{Format(GetShare(value))},{Format((double)_scale.GetOffset(value.Total) * 100)}"));
        }
    }

    private string GetDescription()
    {
        AccountValue first = Values[0];
        AccountValue last = Values[^1];

        return Localizer[
            BudgetMudTexts.VALUE_CHART,
            BudgetLabels.GetDate(Localizer, first.Date, Today),
            MoneyText.Format(first.Total),
            BudgetLabels.GetDate(Localizer, last.Date, Today),
            MoneyText.Format(last.Total)];
    }

    // Место дня по горизонтали в процентах. Между точками бывает разное число дней, поэтому считается от дат.
    private double GetShare(AccountValue value)
    {
        int first = Values[0].Date.DayNumber;

        return 100.0 * (value.Date.DayNumber - first) / (Values[^1].Date.DayNumber - first);
    }

    private string GetLeft(AccountValue value)
    {
        return $"left:{Format(GetShare(value))}%";
    }

    private string GetTop(decimal amount)
    {
        return $"top:{Format((double)_scale.GetOffset(amount) * 100)}%";
    }

    private string GetPosition(AccountValue value)
    {
        return $"{GetLeft(value)};{GetTop(value.Total)}";
    }

    // День откликается на курсор до середины расстояния к соседним точкам.
    private string GetZone(int index)
    {
        double share = GetShare(Values[index]);
        double left = index == 0 ? 0 : (GetShare(Values[index - 1]) + share) / 2;
        double right = index == Values.Count - 1 ? 100 : (share + GetShare(Values[index + 1])) / 2;

        return $"left:{Format(left)}%;width:{Format(right - left)}%";
    }

    private static string Format(double number)
    {
        return number.ToString("0.###", CultureInfo.InvariantCulture);
    }
}