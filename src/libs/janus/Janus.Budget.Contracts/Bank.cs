using System.Text.Json.Serialization;

namespace Janus.Budget.Contracts;

/// <summary>
/// Банк, выписку которого можно загрузить.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<Bank>))]
public enum Bank
{
    /// <summary>
    /// Альфа-Банк.
    /// </summary>
    AlfaBank,
}
