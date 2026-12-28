using Dtoriki.Data.Core.FluentConfigurations;
using Janus.Budget.Contracts;
using Janus.Budget.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Janus.Budget.Data.FluentConfigurations;

/// <summary>
/// Конфигурация таблицы сделок.
/// </summary>
/// <exception cref="ArgumentNullException"/>
public sealed class TradeConfiguration : EntityBaseImplConfiguration<TradeEntity, Guid>
{
    private const string TABLE_NAME = "trades";
    private const int KIND_MAX_LENGTH = 16;

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="TradeConfiguration"/>.
    /// </summary>
    public TradeConfiguration() : base()
    {
    }

    /// <inheritdoc/>
    public override void Configure(EntityTypeBuilder<TradeEntity> builder)
    {
        base.Configure(builder);

        builder.ToTable(TABLE_NAME, table => table.HasCheckConstraint("CK_trades_amounts", "quantity > 0 and amount > 0 and fee >= 0"));

        builder.Property(trade => trade.Id).ValueGeneratedNever();
        builder.Property(trade => trade.UserId).HasColumnName("user_id");
        builder.Property(trade => trade.AccountId).HasColumnName("account_id");
        builder.Property(trade => trade.SecurityId).HasColumnName("security_id");
        builder.Property(trade => trade.Kind).HasColumnName("kind").HasConversion<string>().HasMaxLength(KIND_MAX_LENGTH);
        builder.Property(trade => trade.Date).HasColumnName("date");
        builder.Property(trade => trade.Quantity).HasColumnName("quantity");
        builder.Property(trade => trade.Amount)
            .HasColumnName("amount")
            .HasPrecision(JanusBudgetContext.AMOUNT_PRECISION, BudgetLimits.AMOUNT_SCALE);
        builder.Property(trade => trade.Fee)
            .HasColumnName("fee")
            .HasPrecision(JanusBudgetContext.AMOUNT_PRECISION, BudgetLimits.AMOUNT_SCALE);
        builder.Property(trade => trade.AffectsMoney).HasColumnName("affects_money");

        // Счёт со сделками и бумагу из них удалить нельзя: вместе с ними изменилась бы история.
        builder.HasOne<AccountEntity>().WithMany().HasForeignKey(trade => trade.AccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(trade => trade.Security).WithMany().HasForeignKey(trade => trade.SecurityId).OnDelete(DeleteBehavior.Restrict);
    }

    /// <inheritdoc/>
    protected override void ConfigureIndexes(EntityTypeBuilder<TradeEntity> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.HasKey(trade => trade.Id);
        builder.HasIndex(trade => new { trade.UserId, trade.AccountId, trade.Date });
    }
}
