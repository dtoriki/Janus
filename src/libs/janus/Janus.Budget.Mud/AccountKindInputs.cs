using Janus.Budget.Contracts;

namespace Janus.Budget.Mud;

/*
 * Данные всех видов счёта в одной форме. При смене вида введённое для прежнего сохраняется до закрытия формы.
 */
internal sealed class AccountKindInputs
{
    public CreditAccountInput Credit { get; }

    public BrokerageAccountInput Brokerage { get; } = new();

    public IReadOnlyList<AccountKindInput> All { get; }

    public AccountKindInput Selected { get; set; }

    // Без счёта выбран обычный вид.
    public AccountKindInputs(AccountDetails? account = null)
    {
        OrdinaryAccountInput ordinary = new();
        Credit = account is CreditAccountDetails credit ? new CreditAccountInput(credit) : new CreditAccountInput();
        All = [ordinary, Credit, Brokerage];
        Selected = account switch
        {
            CreditAccountDetails => Credit,
            BrokerageAccountDetails => Brokerage,
            _ => ordinary,
        };
    }
}