using Dtoriki.Data.Core.FluentConfigurations;
using Janus.Budget.Contracts;
using Janus.Budget.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Janus.Budget.Data.FluentConfigurations;

/// <summary>
/// Конфигурация таблицы с данными кредитных счетов.
/// </summary>
/// <exception cref="ArgumentNullException"/>
public sealed class CreditAccountConfiguration : EntityBaseImplConfiguration<CreditAccountEntity, Guid>
{
    private const string TABLE_NAME = "credit_accounts";

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="CreditAccountConfiguration"/>.
    /// </summary>
    public CreditAccountConfiguration() : base()
    {
    }

    /// <inheritdoc/>
    public override void Configure(EntityTypeBuilder<CreditAccountEntity> builder)
    {
        base.Configure(builder);

        builder.ToTable(TABLE_NAME);

        builder.Property(credit => credit.Id).HasColumnName("account_id").ValueGeneratedNever();
        builder.Property(credit => credit.Limit)
            .HasColumnName("credit_limit")
            .HasPrecision(JanusBudgetContext.AMOUNT_PRECISION, BudgetLimits.AMOUNT_SCALE);
        builder.Property(credit => credit.GraceDays).HasColumnName("grace_days");
        builder.Property(credit => credit.GraceEndsOn).HasColumnName("grace_ends_on");
        builder.Property(credit => credit.GraceEndSetOn).HasColumnName("grace_end_set_on");

        // Без самого счёта эти данные не нужны.
        builder.HasOne<AccountEntity>().WithOne().HasForeignKey<CreditAccountEntity>(credit => credit.Id).OnDelete(DeleteBehavior.Cascade);
    }

    /// <inheritdoc/>
    protected override void ConfigureIndexes(EntityTypeBuilder<CreditAccountEntity> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.HasKey(credit => credit.Id);
    }
}
