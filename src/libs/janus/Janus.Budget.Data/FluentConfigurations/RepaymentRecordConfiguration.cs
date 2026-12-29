using Janus.Budget.Contracts;
using Janus.Budget.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Janus.Budget.Data.FluentConfigurations;

/// <summary>
/// Конфигурация таблицы записей банка о погашениях.
/// </summary>
/// <exception cref="ArgumentNullException"/>
public sealed class RepaymentRecordConfiguration : IEntityTypeConfiguration<RepaymentRecordEntity>
{
    private const string TABLE_NAME = "repayment_records";

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="RepaymentRecordConfiguration"/>.
    /// </summary>
    public RepaymentRecordConfiguration()
    {
    }

    /// <summary>
    /// Задаёт таблицу, столбцы, ключ и связь с погашением.
    /// </summary>
    /// <param name="builder">Построитель сущности.</param>
    /// <exception cref="ArgumentNullException">Выбрасывается, если <paramref name="builder"/> равен <see langword="null"/>.</exception>
    public void Configure(EntityTypeBuilder<RepaymentRecordEntity> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable(TABLE_NAME);
        builder.HasKey(record => new { record.UserId, record.ImportKey });
        builder.Property(record => record.UserId).HasColumnName("user_id");
        builder.Property(record => record.ImportKey).HasColumnName("import_key").HasMaxLength(OperationConfiguration.IMPORT_KEY_MAX_LENGTH);
        builder.Property(record => record.OperationId).HasColumnName("operation_id");
        builder.Property(record => record.Amount)
            .HasColumnName("amount")
            .HasPrecision(JanusBudgetContext.AMOUNT_PRECISION, BudgetLimits.AMOUNT_SCALE);
        builder.Property(record => record.AccountId).HasColumnName("account_id");
        builder.Property(record => record.OpeningChange)
            .HasColumnName("opening_change")
            .HasPrecision(JanusBudgetContext.AMOUNT_PRECISION, BudgetLimits.AMOUNT_SCALE);
        builder.HasOne<AccountEntity>().WithMany().HasForeignKey(record => record.AccountId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<OperationEntity>().WithMany().HasForeignKey(record => record.OperationId).OnDelete(DeleteBehavior.Cascade);
    }
}
