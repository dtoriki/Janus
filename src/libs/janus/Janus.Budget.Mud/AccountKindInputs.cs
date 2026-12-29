using Janus.Budget.Contracts;

namespace Janus.Budget.Mud;

/*
 * Данные всех видов счёта в одной форме. При смене вида введённое для прежнего сохраняется до закрытия формы.
 */
internal sealed class AccountKindInputs
{
    public CreditAccountInput Credit { get; }

    public BrokerageAccountInput Brokerage { get; } = new();

    public SavingsAccountInput Savings { get; }

    public IReadOnlyList<AccountKindInput> All { get; }

    public AccountKindInput Selected { get; set; }

    // Без счёта выбран обычный вид. settings — данные вида, узнанные по выписке: они нужны, если счёт ещё не этого вида.
    public AccountKindInputs(AccountDetails? account = null, SaveAccountRequest? settings = null)
    {
        OrdinaryAccountInput ordinary = new();
        Credit = account is CreditAccountDetails credit ? new CreditAccountInput(credit) : new CreditAccountInput();
        Savings = account is SavingsAccountDetails savings
            ? new SavingsAccountInput(savings)
            : new SavingsAccountInput() { Basis = (settings as SaveSavingsAccountRequest)?.Basis };
        All = [ordinary, Credit, Brokerage, Savings];
        Selected = account switch
        {
            CreditAccountDetails => Credit,
            BrokerageAccountDetails => Brokerage,
            SavingsAccountDetails => Savings,
            _ => ordinary,
        };
    }
}