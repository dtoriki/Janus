using System.Globalization;
using Janus.Budget.Contracts;
using Janus.Budget.Mud.Resources;
using Janus.Mud;
using Microsoft.Extensions.Localization;

namespace Janus.Budget.Mud;

/*
 * Подписи и значения для карточки операции. Данные, которых нет, пропускаются.
 */
internal static class OperationFacts
{
    // Так банк называет кэшбэк в рублях.
    private const string RUBLES = "Рубли";

    // Части номера счёта: балансовый счёт, валюта, контрольная цифра, отделение, порядковый номер.
    private static readonly int[] _numberParts = [5, 3, 1, 4, 7];

    // Данные, которые есть только в Janus.
    public static (string Label, string Value)[] GetOwn(IStringLocalizer localizer, JanusMask mask, OperationDetails operation, IReadOnlyList<MccDetails> mccs)
    {
        // Перевод сверх долга состоит из двух частей.
        MoneyText money = new(mask);
        bool isSplit = operation.Kind == OperationKind.Transfer && operation.Repaid > 0 && operation.Repaid < operation.Amount;

        return Select(
            localizer,
            (BudgetMudTexts.REPAYMENT, isSplit ? money.Format(operation.Repaid) : null),
            (BudgetMudTexts.FACT_TOP_UP, isSplit ? money.Format(operation.Amount - operation.Repaid) : null),
            (BudgetMudTexts.FACT_OWN_CATEGORY, operation.Category),
            (BudgetMudTexts.FACT_MCC, operation.Mcc is null ? null : MccNames.GetLabel(mccs, operation.Mcc)));
    }

    // Данные строки банка. Дни и MCC показаны, только если они не совпадают с данными операции.
    public static (string Label, string Value)[] GetRecord(
        IStringLocalizer localizer,
        JanusMask mask,
        StatementRecord record,
        OperationDetails operation,
        string accountName,
        IReadOnlyList<MccDetails> mccs)
    {
        string currency = record.Currency ?? "₽";

        return Select(
            localizer,
            (BudgetMudTexts.FIELD_ACCOUNT, Join(mask.Show(record, nameof(record.AccountName)) ?? accountName, FormatNumber(mask.Show(record, nameof(record.AccountNumber))))),
            (BudgetMudTexts.FACT_CARD, Join(mask.Show(record, nameof(record.CardName)), mask.Show(record, nameof(record.CardNumber)))),
            (BudgetMudTexts.FACT_KIND, localizer[record.Kind == OperationKind.Income ? BudgetMudTexts.RECORD_IN : BudgetMudTexts.RECORD_OUT]),
            (BudgetMudTexts.FACT_AMOUNT, mask.Protect($"{record.Amount.ToString("N2", CultureInfo.CurrentCulture)}\u00a0{currency}")),
            (BudgetMudTexts.FIELD_DATE, record.Date == operation.Date ? null : GetDate(localizer, record.Date)),
            (BudgetMudTexts.FACT_POSTED_ON, record.PostedOn is null || record.PostedOn == record.Date ? null : GetDate(localizer, record.PostedOn.Value)),
            (BudgetMudTexts.FACT_STATUS, record.Status),
            (BudgetMudTexts.FACT_BANK_CATEGORY, record.Category),
            (BudgetMudTexts.FACT_MCC, record.Mcc is null || record.Mcc == operation.Mcc ? null : MccNames.GetLabel(mccs, record.Mcc)),
            (BudgetMudTexts.FACT_CASHBACK, GetCashback(mask, record)),
            (BudgetMudTexts.FACT_COMMENT, mask.Show(record, nameof(record.Comment))),
            (BudgetMudTexts.FACT_CONTRACT, GetContract(localizer, mask, record)),
            (BudgetMudTexts.FACT_DESCRIPTION, mask.Show(record, nameof(record.Description))));
    }

    // Откуда взялась операция и когда она появилась, по часам пользователя.
    public static string GetSource(IStringLocalizer localizer, OperationCard card)
    {
        DateTime time = card.CreatedAt.LocalDateTime;
        string source = localizer[card switch
        {
            { Records.Count: 0 } => BudgetMudTexts.SOURCE_MANUAL,
            { Bank: Bank.AlfaBank } => BudgetMudTexts.ALFA_BANK,
            _ => BudgetMudTexts.SOURCE_STATEMENT,
        }];

        return $"{source}, {GetDate(localizer, DateOnly.FromDateTime(time))}, {time.ToString("t", CultureInfo.CurrentCulture)}";
    }

    // Остаток до и после операции. Долг кредитного счёта подписан один раз, если он был и остался.
    public static string GetBalance(IStringLocalizer localizer, JanusMask mask, BalanceStep balance, bool isCredit)
    {
        MoneyText money = new(mask);

        if (isCredit && balance.Before <= 0 && balance.After <= 0)
        {
            return localizer[BudgetMudTexts.CREDIT_DEBT_AMOUNT, $"{money.FormatNumber(-balance.Before)} → {money.Format(-balance.After)}"];
        }

        return $"{BudgetLabels.GetBalance(localizer, mask, balance.Before, isCredit)} → {BudgetLabels.GetBalance(localizer, mask, balance.After, isCredit)}";
    }

    public static string GetDate(IStringLocalizer localizer, DateOnly date)
    {
        return date.ToString(localizer[BudgetMudTexts.DATE_WITH_YEAR_FORMAT], CultureInfo.CurrentCulture);
    }

    // Номер другой длины и отметка маски остаются как есть.
    public static string? FormatNumber(string? number)
    {
        if (number?.Length != _numberParts.Sum())
        {
            return number;
        }

        return string.Join(' ', _numberParts.Select((length, index) => number.Substring(_numberParts.Take(index).Sum(), length)));
    }

    private static string? GetContract(IStringLocalizer localizer, JanusMask mask, StatementRecord record)
    {
        string? number = mask.Show(record, nameof(record.ContractNumber));

        return number is null || record.ContractDate is null
            ? number
            : localizer[BudgetMudTexts.CONTRACT_WITH_DATE, number, GetDate(localizer, record.ContractDate.Value)];
    }

    private static string? GetCashback(JanusMask mask, StatementRecord record)
    {
        if (record.Cashback is null)
        {
            return null;
        }

        MoneyText money = new(mask);

        return record.CashbackUnit == RUBLES
            ? money.Format(record.Cashback.Value)
            : Join(money.FormatNumber(record.Cashback.Value), record.CashbackUnit);
    }

    private static string? Join(string? first, string? second, string separator = ", ")
    {
        string text = string.Join(separator, new[] { first, second }.Where(part => !string.IsNullOrWhiteSpace(part)));

        return text.Length == 0 ? null : text;
    }

    private static (string Label, string Value)[] Select(IStringLocalizer localizer, params (string Key, string? Value)[] facts)
    {
        return facts
            .Where(fact => !string.IsNullOrWhiteSpace(fact.Value))
            .Select(fact => (localizer[fact.Key].Value, fact.Value!))
            .ToArray();
    }
}
