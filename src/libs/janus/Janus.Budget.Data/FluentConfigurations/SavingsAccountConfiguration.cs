using Dtoriki.Data.Core.FluentConfigurations;
using Janus.Budget.Contracts;
using Janus.Budget.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Janus.Budget.Data.FluentConfigurations;

/// <summary>
/// Конфигурация таблицы с данными накопительных счетов.
/// </summary>
/// <exception cref="ArgumentNullException"/>
public sealed class SavingsAccountConfiguration : EntityBaseImplConfiguration<SavingsAccountEntity, Guid>
{
    private const string TABLE_NAME = "savings_accounts";
    private const int BASIS_MAX_LENGTH = 32;

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="SavingsAccountConfiguration"/>.
    /// </summary>
    public SavingsAccountConfiguration() : base()
    {
    }

    /// <inheritdoc/>
    public override void Configure(EntityTypeBuilder<SavingsAccountEntity> builder)
    {
        base.Configure(builder);

        builder.ToTable(TABLE_NAME);

        builder.Property(savings => savings.Id).HasColumnName("account_id").ValueGeneratedNever();
        builder.Property(savings => savings.Basis).HasColumnName("basis").HasConversion<string>().HasMaxLength(BASIS_MAX_LENGTH);
        builder.Property(savings => savings.Rate).HasColumnName("rate").HasPrecision(JanusBudgetContext.RATE_PRECISION, BudgetLimits.RATE_SCALE);
        builder.Property(savings => savings.RateLimit)
            .HasColumnName("rate_limit")
            .HasPrecision(JanusBudgetContext.AMOUNT_PRECISION, BudgetLimits.AMOUNT_SCALE);
        builder.Property(savings => savings.BaseRate).HasColumnName("base_rate").HasPrecision(JanusBudgetContext.RATE_PRECISION, BudgetLimits.RATE_SCALE);

        // Без самого счёта эти данные не нужны.
        builder.HasOne<AccountEntity>().WithOne().HasForeignKey<SavingsAccountEntity>(savings => savings.Id).OnDelete(DeleteBehavior.Cascade);
    }

    /// <inheritdoc/>
    protected override void ConfigureIndexes(EntityTypeBuilder<SavingsAccountEntity> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.HasKey(savings => savings.Id);
    }
}
