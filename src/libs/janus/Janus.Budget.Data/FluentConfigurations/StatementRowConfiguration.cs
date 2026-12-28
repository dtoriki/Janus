using Janus.Budget.Contracts;
using Janus.Budget.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Janus.Budget.Data.FluentConfigurations;

/// <summary>
/// Конфигурация таблицы строк банковских выписок.
/// </summary>
/// <exception cref="ArgumentNullException"/>
public sealed class StatementRowConfiguration : IEntityTypeConfiguration<StatementRowEntity>
{
    private const string TABLE_NAME = "statement_rows";

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="StatementRowConfiguration"/>.
    /// </summary>
    public StatementRowConfiguration()
    {
    }

    /// <summary>
    /// Задаёт таблицу, столбцы, ключ и связь со счётом.
    /// </summary>
    /// <param name="builder">Построитель сущности.</param>
    /// <exception cref="ArgumentNullException">Выбрасывается, если <paramref name="builder"/> равен <see langword="null"/>.</exception>
    public void Configure(EntityTypeBuilder<StatementRowEntity> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable(TABLE_NAME);
        builder.HasKey(row => new { row.UserId, row.ImportKey });
        builder.Property(row => row.UserId).HasColumnName("user_id");
        builder.Property(row => row.ImportKey).HasColumnName("import_key").HasMaxLength(OperationConfiguration.IMPORT_KEY_MAX_LENGTH);
        builder.Property(row => row.AccountId).HasColumnName("account_id");
        builder.Property(row => row.AccountNumber).HasColumnName("account_number").HasMaxLength(BudgetLimits.STATEMENT_NAME_MAX_LENGTH);
        builder.Property(row => row.AccountName).HasColumnName("account_name").HasMaxLength(BudgetLimits.STATEMENT_NAME_MAX_LENGTH);
        builder.Property(row => row.Kind).HasColumnName("kind").HasConversion<string>().HasMaxLength(JanusBudgetContext.OPERATION_KIND_MAX_LENGTH);
        builder.Property(row => row.Date).HasColumnName("date");
        builder.Property(row => row.PostedOn).HasColumnName("posted_on");
        builder.Property(row => row.Amount).HasColumnName("amount").HasPrecision(JanusBudgetContext.AMOUNT_PRECISION, BudgetLimits.AMOUNT_SCALE);
        builder.Property(row => row.Currency).HasColumnName("currency").HasMaxLength(BudgetLimits.STATEMENT_NAME_MAX_LENGTH);
        builder.Property(row => row.Description).HasColumnName("description").HasMaxLength(BudgetLimits.STATEMENT_TEXT_MAX_LENGTH);
        builder.Property(row => row.CardName).HasColumnName("card_name").HasMaxLength(BudgetLimits.STATEMENT_NAME_MAX_LENGTH);
        builder.Property(row => row.CardNumber).HasColumnName("card_number").HasMaxLength(BudgetLimits.STATEMENT_NAME_MAX_LENGTH);
        builder.Property(row => row.Status).HasColumnName("status").HasMaxLength(BudgetLimits.STATEMENT_NAME_MAX_LENGTH);
        builder.Property(row => row.Category).HasColumnName("category").HasMaxLength(BudgetLimits.STATEMENT_NAME_MAX_LENGTH);
        builder.Property(row => row.Mcc).HasColumnName("mcc").HasMaxLength(MccCode.LENGTH);
        builder.Property(row => row.Cashback).HasColumnName("cashback").HasPrecision(JanusBudgetContext.AMOUNT_PRECISION, BudgetLimits.AMOUNT_SCALE);
        builder.Property(row => row.CashbackUnit).HasColumnName("cashback_unit").HasMaxLength(BudgetLimits.STATEMENT_NAME_MAX_LENGTH);
        builder.Property(row => row.Comment).HasColumnName("comment").HasMaxLength(BudgetLimits.STATEMENT_TEXT_MAX_LENGTH);
        builder.Property(row => row.ContractNumber).HasColumnName("contract_number").HasMaxLength(BudgetLimits.CONTRACT_NUMBER_MAX_LENGTH);
        builder.Property(row => row.ContractDate).HasColumnName("contract_date");
        builder.HasOne<AccountEntity>().WithMany().HasForeignKey(row => row.AccountId).OnDelete(DeleteBehavior.Cascade);
    }
}
