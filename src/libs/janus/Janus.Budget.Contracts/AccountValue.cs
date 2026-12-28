using System.Text.Json.Serialization;

namespace Janus.Budget.Contracts;

/// <summary>
/// Стоимость брокерского счёта в конце дня.
/// </summary>
/// <param name="Date">День.</param>
/// <param name="Money">Свободные деньги в рублях.</param>
/// <param name="Securities">Стоимость бумаг в рублях.</param>
public sealed record AccountValue(DateOnly Date, decimal Money, decimal Securities)
{
    /// <summary>
    /// Возвращает стоимость счёта: деньги вместе с бумагами.
    /// </summary>
    [JsonIgnore]
    public decimal Total => Money + Securities;
}
