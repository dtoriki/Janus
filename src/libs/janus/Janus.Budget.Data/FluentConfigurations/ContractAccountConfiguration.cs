using Janus.Budget.Contracts;
using Janus.Budget.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Janus.Budget.Data.FluentConfigurations;

/// <summary>
/// Конфигурация таблицы кредитных счетов, указанных для договоров.
/// </summary>
/// <exception cref="ArgumentNullException"/>
public sealed class ContractAccountConfiguration : IEntityTypeConfiguration<ContractAccountEntity>
{
    private const string TABLE_NAME = "contract_accounts";

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="ContractAccountConfiguration"/>.
    /// </summary>
    public ContractAccountConfiguration()
    {
    }

    /// <summary>
    /// Задаёт таблицу, столбцы, ключ и связь со счётом.
    /// </summary>
    /// <param name="builder">Построитель сущности.</param>
    /// <exception cref="ArgumentNullException">Выбрасывается, если <paramref name="builder"/> равен <see langword="null"/>.</exception>
    public void Configure(EntityTypeBuilder<ContractAccountEntity> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable(TABLE_NAME);
        builder.HasKey(contract => new { contract.UserId, contract.ContractNumber });
        builder.Property(contract => contract.UserId).HasColumnName("user_id");
        builder.Property(contract => contract.ContractNumber).HasColumnName("contract_number").HasMaxLength(BudgetLimits.CONTRACT_NUMBER_MAX_LENGTH);
        builder.Property(contract => contract.AccountId).HasColumnName("account_id");
        builder.HasOne<AccountEntity>().WithMany().HasForeignKey(contract => contract.AccountId).OnDelete(DeleteBehavior.Cascade);
    }
}
