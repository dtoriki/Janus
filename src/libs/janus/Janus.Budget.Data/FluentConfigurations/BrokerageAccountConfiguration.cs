using Dtoriki.Data.Core.FluentConfigurations;
using Janus.Budget.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Janus.Budget.Data.FluentConfigurations;

/// <summary>
/// Конфигурация таблицы брокерских счетов.
/// </summary>
/// <exception cref="ArgumentNullException"/>
public sealed class BrokerageAccountConfiguration : EntityBaseImplConfiguration<BrokerageAccountEntity, Guid>
{
    private const string TABLE_NAME = "brokerage_accounts";

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="BrokerageAccountConfiguration"/>.
    /// </summary>
    public BrokerageAccountConfiguration() : base()
    {
    }

    /// <inheritdoc/>
    public override void Configure(EntityTypeBuilder<BrokerageAccountEntity> builder)
    {
        base.Configure(builder);

        builder.ToTable(TABLE_NAME);

        builder.Property(brokerage => brokerage.Id).HasColumnName("account_id").ValueGeneratedNever();

        // Без самого счёта признак не нужен.
        builder.HasOne<AccountEntity>().WithOne().HasForeignKey<BrokerageAccountEntity>(brokerage => brokerage.Id).OnDelete(DeleteBehavior.Cascade);
    }

    /// <inheritdoc/>
    protected override void ConfigureIndexes(EntityTypeBuilder<BrokerageAccountEntity> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.HasKey(brokerage => brokerage.Id);
    }
}
