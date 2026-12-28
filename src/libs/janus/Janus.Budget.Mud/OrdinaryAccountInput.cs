using Janus.Budget.Contracts;

namespace Janus.Budget.Mud;

/// <summary>
/// Обычный счёт: кроме общих данных у него ничего нет.
/// </summary>
public sealed class OrdinaryAccountInput : AccountKindInput
{
    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="OrdinaryAccountInput"/>.
    /// </summary>
    public OrdinaryAccountInput() : base()
    {
    }

    /// <inheritdoc/>
    public override SaveAccountRequest CreateRequest(decimal balance, DateOnly today)
    {
        return new SaveAccountRequest();
    }
}
